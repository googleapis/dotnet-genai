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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ClientOptions = Google.GenAI.Types.ClientOptions;
using HttpOptions = Google.GenAI.Types.HttpOptions;
using HttpRetryOptions = Google.GenAI.Types.HttpRetryOptions;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsRuntimeTest
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);
    private const int RetryAfterSeconds = 12;

    private sealed class RequestHandler(
        Func<HttpRequestMessage, CancellationToken, int, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Sends { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken, ++Sends);
    }

    private static Client CreateClient(RequestHandler handler, HttpRetryOptions? retry = null) =>
        new Client(
            vertexAI: false,
            apiKey: "test-key",
            httpOptions: retry == null ? null : new HttpOptions { RetryOptions = retry },
            clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler) });

    private static CreateModelInteraction CreateBody() =>
        new() { Model = "gemini-2.5-flash", Input = "Hello" };

    private static HttpResponseMessage Completed() =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"inter_1\",\"status\":\"completed\"}", Encoding.UTF8, "application/json"),
        };

    private static HttpResponseMessage RateLimited() =>
        new(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            Headers = { RetryAfter = new(TimeSpan.FromSeconds(RetryAfterSeconds)) },
        };

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CreateAsync_CanceledSendIsNotRetried(bool hostRetryOptions)
    {
        using var caller = new CancellationTokenSource();
        using var handler = new RequestHandler((_, token, _) =>
        {
            caller.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The request did not receive cancellation.");
        });
        using var client = CreateClient(
            handler, hostRetryOptions ? new HttpRetryOptions { Attempts = 3, InitialDelay = 0.01, MaxDelay = 0.05 } : null);

        OperationCanceledException error = await AssertCanceledAsync(
            client.Interactions.CreateAsync(CreateBody(), cancellationToken: caller.Token));
        Assert.AreEqual(caller.Token, error.CancellationToken, "The exception must carry the caller's token.");
        Assert.AreEqual(1, handler.Sends);
    }

    [TestMethod]
    public async Task CreateAsync_ExhaustedConnectionRetriesRethrowLastException()
    {
        var lastError = new HttpRequestException("The final send failed.");
        using var handler = new RequestHandler((_, _, attempt) =>
        {
            throw attempt == 3 ? lastError : new HttpRequestException("The send failed.");
        });
        using var client = CreateClient(handler, new HttpRetryOptions { Attempts = 3, InitialDelay = 0.01, MaxDelay = 0.02 });

        var error = await Assert.ThrowsExceptionAsync<HttpRequestException>(
            () => client.Interactions.CreateAsync(CreateBody()).WaitAsync(TestTimeout));
        Assert.AreSame(lastError, error);
        Assert.AreEqual(3, handler.Sends);
    }

    [TestMethod]
    public async Task CreateAsync_RetryAfterIsCappedByMaxDelay()
    {
        using var rateLimited = RateLimited();
        using var completed = Completed();
        using var handler = new RequestHandler((_, _, attempt) => Task.FromResult(attempt == 1 ? rateLimited : completed));
        using var client = CreateClient(handler, new HttpRetryOptions { Attempts = 2, InitialDelay = 0.01, MaxDelay = 0.2 });
        using var caller = new CancellationTokenSource();

        Task request = client.Interactions.CreateAsync(CreateBody(), cancellationToken: caller.Token);
        try
        {
            await request.WaitAsync(TestTimeout);
            Assert.AreEqual(2, handler.Sends);
        }
        finally
        {
            await CancelAndDrainAsync(caller, request);
        }
    }

    [TestMethod]
    public async Task CreateAsync_CancellationInterruptsRetryDelay()
    {
        using var rateLimited = RateLimited();
        using var completed = Completed();
        var firstSend = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new RequestHandler((_, _, attempt) =>
        {
            firstSend.TrySetResult(true);
            return Task.FromResult(attempt == 1 ? rateLimited : completed);
        });
        using var client = CreateClient(handler, new HttpRetryOptions
        {
            Attempts = 2, InitialDelay = 0.001, MaxDelay = RetryAfterSeconds,
        });
        using var caller = new CancellationTokenSource();

        Task request = client.Interactions.CreateAsync(CreateBody(), cancellationToken: caller.Token);
        try
        {
            await firstSend.Task.WaitAsync(TestTimeout);
            Assert.IsFalse(request.IsCompleted);
            caller.CancelAfter(TimeSpan.FromMilliseconds(100));
            await AssertCanceledAsync(request);
            Assert.AreEqual(1, handler.Sends);
        }
        finally
        {
            await CancelAndDrainAsync(caller, request);
        }
    }

    [TestMethod]
    public async Task CreateAsync_PlainObjectInToolParametersIsWrittenAsEmptyObject()
    {
        string? requestJson = null;
        using var completed = Completed();
        using var handler = new RequestHandler(async (request, token, _) =>
        {
            requestJson = await request.Content!.ReadAsStringAsync(token);
            return completed;
        });
        using var client = CreateClient(handler);
        var body = CreateBody();
        body.Tools = new List<Interactions.Models.Interactions.Tool>
        {
            new Function { Name = "calculate", Parameters = new object() },
        };

        await client.Interactions.CreateAsync(
            body, options: new CreateInteractionOptions { AutomaticContinuation = false }).WaitAsync(TestTimeout);

        Assert.AreEqual(1, handler.Sends);
        Assert.IsNotNull(requestJson);
        JsonNode? parameters = JsonNode.Parse(requestJson)?["tools"]?[0]?["parameters"];
        Assert.IsInstanceOfType<JsonObject>(parameters);
        Assert.AreEqual(0, parameters!.AsObject().Count);
    }

    [TestMethod]
    public void InteractionStatus_UnknownValuesHaveValueEqualityWithoutInterning()
    {
        const string unknown = "queued_for_future";
        var first = InteractionStatus.Of(unknown);
        var second = InteractionStatus.Of(unknown);

        Assert.AreNotSame(first, second);
        Assert.IsTrue(first.Equals(second));
        Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        Assert.IsFalse(first.IsKnown());
        Assert.AreSame(InteractionStatus.Completed, InteractionStatus.Of("completed"));
        Assert.IsFalse(InteractionStatus.Values().Any(value => value.Value == unknown));
    }

    [TestMethod]
    public void GaosAssembly_ExcludesInteractionsLiveSurface()
    {
        string[] liveTypes = typeof(Client).Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith("Google.GenAI.Interactions", StringComparison.Ordinal) == true)
            .Where(type => type.Name.Contains("AuthToken")
                || type.Name is "ClientEvent" or "ServerEvent" or "WorldPrompt" or "UserActionInput")
            .Select(type => type.FullName!)
            .ToArray();

        Assert.AreEqual(0, liveTypes.Length, string.Join(", ", liveTypes));
        Assert.IsNull(typeof(Interactions.IInteractions).GetProperty("AuthTokens"));
        Assert.IsNull(typeof(Interactions.Interactions).GetProperty("AuthTokens"));
        Assert.IsFalse(InteractionStatus.Values().Any(value => value.Value == "idle"));
    }

    private static async Task<OperationCanceledException> AssertCanceledAsync(Task operation)
    {
        try
        {
            await operation.WaitAsync(TestTimeout);
        }
        catch (OperationCanceledException error)
        {
            return error;
        }
        throw new AssertFailedException("The operation completed without cancellation.");
    }

    private static async Task CancelAndDrainAsync(CancellationTokenSource caller, Task operation)
    {
        caller.Cancel();
        if (await Task.WhenAny(operation, Task.Delay(TimeSpan.FromSeconds(RetryAfterSeconds + 2))) == operation)
        {
            _ = operation.Exception;
        }
    }
}
