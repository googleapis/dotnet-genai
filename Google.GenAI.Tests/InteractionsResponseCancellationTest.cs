// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Errors;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsResponseCancellationTest
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(2);

    public enum CancellationSource
    {
        Caller,
        Enumerator,
        RequestTimeout,
    }

    private sealed class PendingResponseStream : Stream
    {
        private readonly MemoryStream _prefix;
        private readonly TaskCompletionSource<bool> _readStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<int> _readReleased =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public PendingResponseStream(string prefix) =>
            _prefix = new MemoryStream(Encoding.UTF8.GetBytes(prefix), writable: false);

        public Task ReadStarted => _readStarted.Task;

        public override bool CanRead => _prefix.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = _prefix.Read(buffer.Span);
            if (read != 0)
            {
                return read;
            }

            Task<int> pendingRead = _readReleased.Task.WaitAsync(cancellationToken);
            _readStarted.TrySetResult(true);
            return await pendingRead;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public async Task ReleaseAndDrainAsync(Task operation)
        {
            _readReleased.TrySetResult(0);
            if (await Task.WhenAny(operation, Task.Delay(TestTimeout)) == operation)
            {
                _ = operation.Exception;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _readReleased.TrySetResult(0);
                _prefix.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class ResponseHandler(HttpResponseMessage response, HttpMethod expectedMethod) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Assert.AreEqual(expectedMethod, request.Method);
            return Task.FromResult(response);
        }
    }

    private static HttpResponseMessage CreateResponse(PendingResponseStream body, string mediaType) =>
        new(HttpStatusCode.OK)
        {
            Content = new StreamContent(body) { Headers = { ContentType = new MediaTypeHeaderValue(mediaType) } },
        };

    private static async Task CollectAsync(
        IAsyncEnumerable<InteractionSSEStreamEvent> stream,
        List<InteractionSSEStreamEvent> events,
        CancellationToken cancellationToken)
    {
        await foreach (var item in stream.WithCancellation(cancellationToken))
        {
            events.Add(item);
        }
    }

    [TestMethod]
    [DataRow(CancellationSource.Caller, true, true)]
    [DataRow(CancellationSource.Caller, false, true)]
    [DataRow(CancellationSource.Enumerator, true, true)]
    [DataRow(CancellationSource.Enumerator, false, true)]
    [DataRow(CancellationSource.RequestTimeout, true, true)]
    [DataRow(CancellationSource.Caller, true, false)]
    [DataRow(CancellationSource.RequestTimeout, true, false)]
    public async Task CreateAsync_InterruptsPendingEventStreamRead(
        CancellationSource source, bool withTimeout, bool automaticContinuation)
    {
        using var body = new PendingResponseStream(
            "event: interaction.created\ndata: {\"event_type\":\"interaction.created\"," +
            "\"interaction\":{\"id\":\"inter_1\",\"status\":\"in_progress\"}}\n\n");
        using var httpResponse = CreateResponse(body, "text/event-stream");
        using var handler = new ResponseHandler(httpResponse, HttpMethod.Post);
        using var client = InteractionsContinuationTestSupport.MakeClient(handler);
        using var caller = new CancellationTokenSource();
        using var enumerator = new CancellationTokenSource();
        TimeSpan? timeout = source == CancellationSource.RequestTimeout
            ? RequestTimeout
            : withTimeout ? TimeSpan.FromMinutes(1) : null;

        var request = CreateInteractionRequestBody.CreateCreateModelInteraction(
            new CreateModelInteraction { Model = "gemini-2.5-flash", Input = "Hello", Stream = true });
        var response = await client.Interactions.CreateAsync(
            request, options: new CreateInteractionOptions
            {
                RetryConfig = InteractionsContinuationTestSupport.NoRetries,
                AutomaticContinuation = automaticContinuation,
                Timeout = timeout,
            },
            cancellationToken: caller.Token)
            .WaitAsync(TestTimeout);
        Assert.IsNotNull(response.InteractionSSEStreamEvent);

        var events = new List<InteractionSSEStreamEvent>();
        Task read = CollectAsync(response.InteractionSSEStreamEvent, events, enumerator.Token);
        try
        {
            await body.ReadStarted.WaitAsync(TestTimeout);
            if (source == CancellationSource.RequestTimeout)
            {
                await Assert.ThrowsExceptionAsync<ContinuationTimeoutException>(() => read.WaitAsync(TestTimeout));
            }
            else
            {
                Assert.IsFalse(read.IsCompleted);
                (source == CancellationSource.Caller ? caller : enumerator).Cancel();
                await AssertCanceledAsync(read);
            }

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(1, handler.Requests);
        }
        finally
        {
            await body.ReleaseAndDrainAsync(read);
        }
    }

    [TestMethod]
    public async Task GetAsync_CallerCancellationInterruptsPendingJsonRead()
    {
        using var body = new PendingResponseStream("{\"id\":\"inter_1\",\"status\":\"completed\"}");
        using var httpResponse = CreateResponse(body, "application/json");
        using var handler = new ResponseHandler(httpResponse, HttpMethod.Get);
        using var client = InteractionsContinuationTestSupport.MakeClient(handler);
        using var caller = new CancellationTokenSource();

        Task read = client.Interactions.GetAsync(
            "inter_1",
            options: new GetInteractionByIdOptions { RetryConfig = InteractionsContinuationTestSupport.NoRetries },
            cancellationToken: caller.Token);
        try
        {
            await body.ReadStarted.WaitAsync(TestTimeout);
            Assert.IsFalse(read.IsCompleted);
            caller.Cancel();
            await AssertCanceledAsync(read);
            Assert.AreEqual(1, handler.Requests);
        }
        finally
        {
            await body.ReleaseAndDrainAsync(read);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CreateAsync_VariantOverloadForwardsTimeout(bool agent)
    {
        using var body = new PendingResponseStream("{\"id\":\"inter_1\",\"status\":\"completed\"}");
        using var httpResponse = CreateResponse(body, "application/json");
        using var handler = new ResponseHandler(httpResponse, HttpMethod.Post);
        using var client = InteractionsContinuationTestSupport.MakeClient(handler);

        var interactions = client.Interactions;
        Task read = agent
            ? interactions.CreateAsync(
                createAgentInteraction: new CreateAgentInteraction { Agent = AgentOption.DeepResearchPreview042026, Input = "Hello" },
                options: new CreateInteractionOptions
                {
                    RetryConfig = InteractionsContinuationTestSupport.NoRetries,
                    Timeout = RequestTimeout,
                })
            : interactions.CreateAsync(
                createModelInteraction: new CreateModelInteraction { Model = "gemini-2.5-flash", Input = "Hello" },
                options: new CreateInteractionOptions
                {
                    RetryConfig = InteractionsContinuationTestSupport.NoRetries,
                    Timeout = RequestTimeout,
                });
        try
        {
            await body.ReadStarted.WaitAsync(TestTimeout);
            await Assert.ThrowsExceptionAsync<ContinuationTimeoutException>(() => read.WaitAsync(TestTimeout));
            Assert.AreEqual(1, handler.Requests);
        }
        finally
        {
            await body.ReleaseAndDrainAsync(read);
        }
    }

    private static async Task AssertCanceledAsync(Task operation)
    {
        try
        {
            await operation.WaitAsync(TestTimeout);
            Assert.Fail("The operation completed without cancellation.");
        }
        catch (OperationCanceledException)
        {
        }
    }
}
