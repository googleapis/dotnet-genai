/*
 * Copyright 2026 Google LLC
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      https://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Utils.Sse;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests
{
    [JsonSerializable(typeof(string))]
    internal partial class InteractionsEventStreamTestJsonContext : JsonSerializerContext
    {
    }

    [TestClass]
    public class InteractionsEventStreamTest
    {
        private static readonly JsonTypeInfo<string> StringTypeInfo =
            InteractionsEventStreamTestJsonContext.Default.String;

        private static HttpResponseMessage SseResponse(string body) =>
            new HttpResponseMessage { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };

        private static async Task<List<string>> Collect(IAsyncEnumerable<string> stream)
        {
            var items = new List<string>();
            await foreach (var item in stream)
            {
                items.Add(item);
            }
            return items;
        }

        [TestMethod]
        public async Task AsAsyncEnumerable_EnumeratesAllItems()
        {
            using var response = SseResponse("data: first\n\ndata: second\n\ndata: third\n\n");

            var items = await Collect(response.AsAsyncEnumerable(StringTypeInfo));

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, items);
        }

        [TestMethod]
        public async Task AsAsyncEnumerable_StopsAtSentinel()
        {
            using var response = SseResponse("data: item1\n\ndata: item2\n\ndata: [DONE]\n\ndata: item3\n\n");

            var items = await Collect(response.AsAsyncEnumerable(StringTypeInfo, sentinelValue: "[DONE]"));

            CollectionAssert.AreEqual(new[] { "item1", "item2" }, items);
        }

        [TestMethod]
        public async Task AsAsyncEnumerable_Cancellation()
        {
            using var response = SseResponse("data: item1\n\ndata: item2\n\n");
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            int itemsRead = 0;
            OperationCanceledException? thrown = null;
            try
            {
                await foreach (var _ in response.AsAsyncEnumerable(StringTypeInfo).WithCancellation(cts.Token))
                {
                    itemsRead++;
                }
            }
            catch (OperationCanceledException ex)
            {
                thrown = ex;
            }

            Assert.IsNotNull(thrown);
            Assert.AreEqual(cts.Token, thrown.CancellationToken);
            Assert.AreEqual(0, itemsRead);
        }

        private sealed class TrackedStream : MemoryStream
        {
            public TrackedStream(byte[] buffer) : base(buffer)
            {
            }

            public bool Disposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                Disposed = true;
                base.Dispose(disposing);
            }
        }

        [TestMethod]
        public async Task AsAsyncEnumerable_EarlyBreakStopsReading()
        {
            var stream = new TrackedStream(Encoding.UTF8.GetBytes("data: hello\n\ndata: world\n\n"));
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
            using var response = new HttpResponseMessage { Content = content };

            int itemsRead = 0;
            await foreach (var item in response.AsAsyncEnumerable(StringTypeInfo))
            {
                Assert.AreEqual("hello", item);
                itemsRead++;
                break;
            }

            Assert.AreEqual(1, itemsRead);
            Assert.IsTrue(stream.Disposed, "Breaking out of SSE enumeration must dispose the underlying response stream.");
        }
    }
}
