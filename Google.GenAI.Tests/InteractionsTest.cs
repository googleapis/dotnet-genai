// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using System.Linq;
using Google.GenAI.Types;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace Google.GenAI.Tests
{
    [TestClass]
    public class InteractionsTest
    {
        private class FakeHttpMessageHandler : HttpMessageHandler
        {
            public Func<HttpRequestMessage, Task<HttpResponseMessage>> Handler { get; set; } = default!;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Handler(request);
            }
        }

        [TestMethod]
        public async Task TestInteractions_GeminiUrlAndAuth()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var client = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            // Call interactions endpoint
            var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello"
            });
            await client.Interactions.CreateAsync(body);

            Assert.IsNotNull(capturedRequest);
            // Verify path/URL
            Assert.AreEqual($"https://generativelanguage.googleapis.com/{ApiClient.GoogleAiApiDefaultVersion}/interactions", capturedRequest.RequestUri?.AbsoluteUri);
            // Verify header
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-api-key"));
            Assert.AreEqual("my-gemini-key", string.Join("", capturedRequest.Headers.GetValues("x-goog-api-key")));
            // Verify default API Revision
            Assert.IsTrue(capturedRequest.Headers.Contains("Api-Revision"));
            Assert.AreEqual("2026-05-20", string.Join("", capturedRequest.Headers.GetValues("Api-Revision")));
            // Verify User-Agent and x-goog-api-client
            var userAgent = capturedRequest.Headers.UserAgent.ToString();
            StringAssert.StartsWith(userAgent, "google-genai-sdk/");
            StringAssert.Contains(userAgent, "gl-dotnet/");
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-api-client"));
            Assert.AreEqual(userAgent, string.Join(" ", capturedRequest.Headers.GetValues("x-goog-api-client")));
        }

        [TestMethod]
        public async Task TestInteractions_GeminiExplicitApiVersion()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);
            var options = new ClientOptions { HttpClientFactory = () => httpClient };

            var client = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options, httpOptions: new HttpOptions { ApiVersion = "v1alpha" });

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                });
            };

            var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello"
            });
            await client.Interactions.CreateAsync(body);

            Assert.IsNotNull(capturedRequest);
            Assert.AreEqual("https://generativelanguage.googleapis.com/v1alpha/interactions", capturedRequest.RequestUri?.AbsoluteUri);
        }

        [TestMethod]
        public async Task TestInteractions_VertexUrlAndAuth()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var mockCredential = new Mock<ICredential>();
            mockCredential
                .Setup(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("my-oauth-token");

            var httpOptions = new HttpOptions
            {
                Headers = new Dictionary<string, string>
                {
                    { "x-goog-user-project", "my-quota-project" },
                    { "Api-Revision", "2026-99-99" }
                }
            };

            var client = new Client(
                vertexAI: true,
                project: "my-project",
                location: "us-central1",
                credential: mockCredential.Object,
                httpOptions: httpOptions,
                clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            // Call interactions endpoint
            var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello"
            });
            await client.Interactions.CreateAsync(body);

            Assert.IsNotNull(capturedRequest);
            // Verify path/URL
            Assert.AreEqual("https://us-central1-aiplatform.googleapis.com/v1beta1/projects/my-project/locations/us-central1/interactions", capturedRequest.RequestUri?.AbsoluteUri);
            // Verify auth header
            Assert.IsTrue(capturedRequest.Headers.Contains("Authorization"));
            Assert.AreEqual("Bearer my-oauth-token", string.Join("", capturedRequest.Headers.GetValues("Authorization")));
            // Verify custom header propagates
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-user-project"));
            Assert.AreEqual("my-quota-project", string.Join("", capturedRequest.Headers.GetValues("x-goog-user-project")));
            // Verify custom Api-Revision override
            Assert.IsTrue(capturedRequest.Headers.Contains("Api-Revision"));
            Assert.AreEqual("2026-99-99", string.Join("", capturedRequest.Headers.GetValues("Api-Revision")));
            // Verify User-Agent and x-goog-api-client
            var vertexUserAgent = capturedRequest.Headers.UserAgent.ToString();
            StringAssert.StartsWith(vertexUserAgent, "google-genai-sdk/");
            StringAssert.Contains(vertexUserAgent, "gl-dotnet/");
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-api-client"));
            Assert.AreEqual(vertexUserAgent, string.Join(" ", capturedRequest.Headers.GetValues("x-goog-api-client")));
        }

        [TestMethod]
        public async Task TestWebhooks_List()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var client = new Client(vertexAI: true, project: "my-project", location: "us-central1", credential: GoogleCredential.FromAccessToken("my-oauth-token"), clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"webhooks\": []}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            var result = await client.Webhooks.ListAsync();

            Assert.IsNotNull(result);
            Assert.IsNotNull(capturedRequest);
            Assert.AreEqual(HttpMethod.Get, capturedRequest.Method);
            Assert.AreEqual("https://us-central1-aiplatform.googleapis.com/v1beta1/projects/my-project/locations/us-central1/webhooks", capturedRequest.RequestUri?.AbsoluteUri);
            Assert.IsTrue(capturedRequest.Headers.Contains("Authorization"));
            Assert.AreEqual("Bearer my-oauth-token", string.Join("", capturedRequest.Headers.GetValues("Authorization")));
        }

        [TestMethod]
        public async Task TestAgents_List()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var client = new Client(vertexAI: true, project: "my-project", location: "us-central1", credential: GoogleCredential.FromAccessToken("my-oauth-token"), clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"agents\": []}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            var result = await client.Agents.ListAsync();

            Assert.IsNotNull(result);
            Assert.IsNotNull(capturedRequest);
            Assert.AreEqual(HttpMethod.Get, capturedRequest.Method);
            Assert.AreEqual("https://us-central1-aiplatform.googleapis.com/v1beta1/projects/my-project/locations/us-central1/agents", capturedRequest.RequestUri?.AbsoluteUri);
            Assert.IsTrue(capturedRequest.Headers.Contains("Authorization"));
            Assert.AreEqual("Bearer my-oauth-token", string.Join("", capturedRequest.Headers.GetValues("Authorization")));
        }

        [TestMethod]
        public async Task TestInteractions_AsyncOAuthTokenAndCancellation()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            using var cts = new CancellationTokenSource();
            var mockCredential = new Mock<ICredential>();
            mockCredential
                .Setup(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), cts.Token))
                .ReturnsAsync("my-async-oauth-token");

            var client = new Client(
                vertexAI: true,
                project: "my-project",
                location: "us-central1",
                credential: mockCredential.Object,
                clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello"
            });
            await client.Interactions.CreateAsync(body, cancellationToken: cts.Token);

            Assert.IsNotNull(capturedRequest);
            Assert.IsTrue(capturedRequest.Headers.Contains("Authorization"));
            Assert.AreEqual("Bearer my-async-oauth-token", string.Join("", capturedRequest.Headers.GetValues("Authorization")));
            mockCredential.Verify(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), cts.Token), Times.Once);
        }

        [TestMethod]
        public async Task TestInteractionsHttpClient_ApiKeyPrecedenceOverCredentials()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);
            var mockCredential = new Mock<ICredential>();
            var interactionsClient = new InteractionsHttpClient(httpClient, mockCredential.Object);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            };

            var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/test");
            request.Headers.Add("x-goog-api-key", "my-api-key");

            await interactionsClient.SendAsync(request);

            Assert.IsNotNull(capturedRequest);
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-api-key"));
            Assert.IsFalse(capturedRequest.Headers.Contains("Authorization"));
            mockCredential.Verify(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task TestInteractionsHttpClient_PreservesEncodedPathDelimiters()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);
            var capturedUris = new List<string>();
            fakeHandler.Handler = (req) =>
            {
                capturedUris.Add(req.RequestUri!.AbsoluteUri);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            };

            var defaultClient = new InteractionsHttpClient(httpClient);
            await defaultClient.SendAsync(new HttpRequestMessage(
                HttpMethod.Get,
                "https://example.com/v1beta/interactions/id%2F..%2Fadmin?foo=1"));

            var vertexClient = new InteractionsHttpClient(
                httpClient,
                unescapedApiVersionPrefix: "v1beta1/projects/my-project/locations/us-central1");
            await vertexClient.SendAsync(new HttpRequestMessage(
                HttpMethod.Get,
                "https://us-central1-aiplatform.googleapis.com/v1beta1%2Fprojects%2Fmy-project%2Flocations%2Fus-central1/interactions/id%2F..%2Fadmin?foo=1"));

            Assert.AreEqual(
                "https://example.com/v1beta/interactions/id%2F..%2Fadmin?foo=1",
                capturedUris[0]);
            Assert.AreEqual(
                "https://us-central1-aiplatform.googleapis.com/v1beta1/projects/my-project/locations/us-central1/interactions/id%2F..%2Fadmin?foo=1",
                capturedUris[1]);
        }

        [TestMethod]
        public void TestInteractionsHttpClient_RejectsTraversalAndEmptyApiVersionPrefixSegments()
        {
            var httpClient = new HttpClient(new FakeHttpMessageHandler());
            string[] invalidPrefixes =
            {
                "v1beta1/projects/../locations/us-central1",
                "v1beta1/projects/./locations/us-central1",
                "v1beta1//projects/my-project/locations/us-central1",
                "/v1beta1/projects/my-project/locations/us-central1",
                "v1beta1/projects/my-project/locations/us-central1/",
                "v1beta1/projects/my\\project/locations/us-central1",
                "v1beta1/projects/my?project/locations/us-central1",
                "v1beta1/projects/my#project/locations/us-central1",
                "v1beta1/projects/my%2Fproject/locations/us-central1",
                "v1beta1/projects/ /locations/us-central1",
                "v1beta1/projects/my-project/locations/\t",
                "v1beta1/projects/my\rproject/locations/us-central1",
                "v1beta1/projects/my\nproject/locations/us-central1",
                "v1beta1/projects/my\0project/locations/us-central1",
            };

            foreach (string prefix in invalidPrefixes)
            {
                Assert.ThrowsException<ArgumentException>(
                    () => new InteractionsHttpClient(httpClient, unescapedApiVersionPrefix: prefix),
                    $"Expected ArgumentException for prefix '{prefix}'");
            }
        }

        [TestMethod]
        public void TestInteractions_RejectsInvalidVertexProjectAndLocationSegments()
        {
            var options = new ClientOptions { HttpClientFactory = () => new HttpClient(new FakeHttpMessageHandler()) };
            var mockCredential = new Mock<ICredential>();
            string[] invalidSegments = { ".", "..", "a/b", "a\\b", "a?b", "a#b", "a%2Fb", " ", "\t", "a\rb", "a\nb", "a\0b" };

            foreach (string bad in invalidSegments)
            {
                var badProjectClient = new Client(
                    vertexAI: true,
                    project: bad,
                    location: "us-central1",
                    credential: mockCredential.Object,
                    clientOptions: options);
                Assert.ThrowsException<ArgumentException>(
                    () => _ = badProjectClient.Interactions,
                    $"Expected ArgumentException for project '{bad}'");

                var badLocationClient = new Client(
                    vertexAI: true,
                    project: "my-project",
                    location: bad,
                    credential: mockCredential.Object,
                    clientOptions: options);
                Assert.ThrowsException<ArgumentException>(
                    () => _ = badLocationClient.Interactions,
                    $"Expected ArgumentException for location '{bad}'");
            }
        }

        [TestMethod]
        public async Task TestInteractions_VertexEmptyOrSlashedApiVersion_NormalizesPrefix()
        {
            var cases = new (string ApiVersion, string ExpectedPath)[]
            {
                ("", "/projects/my-project/locations/us-central1/interactions"),
                ("/v1beta1/", "/v1beta1/projects/my-project/locations/us-central1/interactions"),
            };

            foreach (var (apiVersion, expectedPath) in cases)
            {
                var fakeHandler = new FakeHttpMessageHandler();
                string? capturedPath = null;
                fakeHandler.Handler = (req) =>
                {
                    capturedPath = req.RequestUri?.AbsolutePath;
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"id\":\"int_1\",\"status\":\"completed\"}", Encoding.UTF8, "application/json")
                    });
                };

                var mockCredential = new Mock<ICredential>();
                mockCredential
                    .Setup(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync("test-token");

                var client = new Client(
                    vertexAI: true,
                    project: "my-project",
                    location: "us-central1",
                    credential: mockCredential.Object,
                    httpOptions: new HttpOptions { ApiVersion = apiVersion },
                    clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(fakeHandler) });

                var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
                {
                    Model = "gemini-2.5-flash",
                    Input = "hello"
                });

                await client.Interactions.CreateAsync(body);
                Assert.AreEqual(expectedPath, capturedPath, $"Unexpected path for ApiVersion='{apiVersion}'");
            }
        }

        [TestMethod]
        public async Task TestInteractionsHttpClient_CloneKeepsContentHeadersAddRejects()
        {
            var interactionsClient = new InteractionsHttpClient(new HttpClient(new FakeHttpMessageHandler()));
            var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/test")
            {
                Content = new ByteArrayContent(new byte[] { 1 }),
            };
            Assert.IsTrue(request.Content.Headers.TryAddWithoutValidation("Content-Type", "not a media type"));

            using var clone = await interactionsClient.CloneAsync(request);

            CollectionAssert.AreEqual(
                new[] { "not a media type" },
                clone.Content!.Headers.GetValues("Content-Type").ToArray());
        }

        [TestMethod]
        public async Task TestInteractions_EmptyToken_ThrowsInvalidOperationException()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var mockCredential = new Mock<ICredential>();
            mockCredential
                .Setup(c => c.GetAccessTokenForRequestAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string?)null);

            var client = new Client(
                vertexAI: true,
                project: "my-project",
                location: "us-central1",
                credential: mockCredential.Object,
                clientOptions: options);

            fakeHandler.Handler = (req) =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            var body = CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello"
            });

            var ex = await Assert.ThrowsExceptionAsync<InvalidOperationException>(
                () => client.Interactions.CreateAsync(body));
            Assert.IsTrue(ex.Message.Contains("Failed to obtain access token from credentials"));
        }

        [TestMethod]
        public async Task TestVoices_List()
        {
            var fakeHandler = new FakeHttpMessageHandler();
            var httpClient = new HttpClient(fakeHandler);

            var options = new ClientOptions
            {
                HttpClientFactory = () => httpClient
            };

            var client = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options);

            HttpRequestMessage? capturedRequest = null;
            fakeHandler.Handler = (req) =>
            {
                capturedRequest = req;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"voices\": []}", Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            };

            var result = await client.Voices.ListAsync();

            Assert.IsNotNull(result);
            Assert.IsNotNull(capturedRequest);
            Assert.AreEqual(HttpMethod.Get, capturedRequest.Method);
            Assert.AreEqual($"https://generativelanguage.googleapis.com/{ApiClient.GoogleAiApiDefaultVersion}/voices", capturedRequest.RequestUri?.AbsoluteUri);
            Assert.IsTrue(capturedRequest.Headers.Contains("x-goog-api-key"));
            Assert.AreEqual("my-gemini-key", string.Join("", capturedRequest.Headers.GetValues("x-goog-api-key")));
        }

        [TestMethod]
        public void TestInteractions_AotAttributes()
        {
            var properties = new[]
            {
                typeof(Client).GetProperty(nameof(Client.Interactions)),
                typeof(Client).GetProperty(nameof(Client.Webhooks)),
                typeof(Client).GetProperty(nameof(Client.Agents)),
                typeof(Client).GetProperty(nameof(Client.Environments)),
                typeof(Client).GetProperty(nameof(Client.Triggers)),
                typeof(Client).GetProperty(nameof(Client.Voices)),
                typeof(Client).GetProperty(nameof(Client.Credentials)),
            };

            var targetFramework = typeof(Client).Assembly.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkName ?? "";
            bool isNet8Assembly = targetFramework.IndexOf(".NETCoreApp", StringComparison.OrdinalIgnoreCase) >= 0;

            foreach (var prop in properties)
            {
                Assert.IsNotNull(prop, "Property should not be null");
                AssertNoExperimentalOrObsoleteAttribute(prop);

                if (isNet8Assembly)
                {
                    var getter = prop.GetGetMethod();
                    Assert.IsNotNull(getter, $"{prop.Name} getter should exist");
                    var rucAttr = getter.GetCustomAttribute<RequiresUnreferencedCodeAttribute>();
                    Assert.IsNull(rucAttr, $"{prop.Name} getter should not have [RequiresUnreferencedCode]");

                    var rdcAttr = getter.GetCustomAttribute<RequiresDynamicCodeAttribute>();
                    Assert.IsNull(rdcAttr, $"{prop.Name} getter should not have [RequiresDynamicCode]");
                }
            }

            AssertNoExperimentalOrObsoleteAttribute(typeof(Google.GenAI.Interactions.GenAI));
            AssertNoExperimentalOrObsoleteAttribute(typeof(Google.GenAI.Interactions.IGenAI));
        }

        private static void AssertNoExperimentalOrObsoleteAttribute(MemberInfo member)
        {
            var experimental = member.GetCustomAttributesData().FirstOrDefault(
                attribute => attribute.AttributeType.FullName == "System.Diagnostics.CodeAnalysis.ExperimentalAttribute");
            Assert.IsNull(experimental, $"{member.Name} should not have [Experimental]");
            Assert.IsNull(member.GetCustomAttribute<ObsoleteAttribute>());
        }

        private sealed class CapturingTraceListener : TraceListener
        {
            public List<(TraceEventType EventType, string? Message)> Events { get; } = new();

            public override void TraceEvent(
                TraceEventCache? eventCache,
                string source,
                TraceEventType eventType,
                int id,
                string? message)
            {
                lock (Events)
                {
                    Events.Add((eventType, message));
                }
            }

            public override void TraceEvent(
                TraceEventCache? eventCache,
                string source,
                TraceEventType eventType,
                int id,
                string? format,
                params object?[]? args)
            {
                string? formatted = format != null && args != null ? string.Format(format, args) : format;
                TraceEvent(eventCache, source, eventType, id, formatted);
            }

            public override void Write(string? message) { }
            public override void WriteLine(string? message) { }
        }

        [TestMethod]
        [DoNotParallelize]
        public void TestExperimentalResourceWarnings_EmitOncePerResource()
        {
            var listener = new CapturingTraceListener();
            var options = new ClientOptions { HttpClientFactory = () => new HttpClient(new FakeHttpMessageHandler()) };
            var client1 = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options);
            var client2 = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options);

            Client.ResetExperimentalWarningsForTesting();
            Trace.Listeners.Add(listener);
            try
            {
                var experimentalAccessors = new (string ResourceName, Func<Client, object> Accessor)[]
                {
                    ("Agents", c => c.Agents),
                    ("Credentials", c => c.Credentials),
                    ("Environments", c => c.Environments),
                    ("Triggers", c => c.Triggers),
                };

                foreach (var (resourceName, accessor) in experimentalAccessors)
                {
                    string expectedMessage = $"{resourceName} usage is experimental and may change in future versions.";

                    // First access emits the exact warning once.
                    Assert.IsNotNull(accessor(client1));
                    var matching = listener.Events
                        .Where(e => e.EventType == TraceEventType.Warning && e.Message == expectedMessage)
                        .ToList();
                    Assert.AreEqual(1, matching.Count, $"Expected 1 warning on first access to {resourceName}.");

                    // Repeated access on same client and another client does not emit again.
                    Assert.IsNotNull(accessor(client1));
                    Assert.IsNotNull(accessor(client2));
                    matching = listener.Events
                        .Where(e => e.EventType == TraceEventType.Warning && e.Message == expectedMessage)
                        .ToList();
                    Assert.AreEqual(1, matching.Count, $"Expected no duplicate warning on repeated access to {resourceName}.");
                }

                // Total warnings should be exactly the 4 experimental resources.
                Assert.AreEqual(4, listener.Events.Count(e => e.EventType == TraceEventType.Warning));
            }
            finally
            {
                Trace.Listeners.Remove(listener);
                Client.ResetExperimentalWarningsForTesting();
            }
        }

        [TestMethod]
        [DoNotParallelize]
        public void TestNonExperimentalResources_DoNotEmitExperimentalWarnings()
        {
            var listener = new CapturingTraceListener();
            var options = new ClientOptions { HttpClientFactory = () => new HttpClient(new FakeHttpMessageHandler()) };
            var client = new Client(vertexAI: false, apiKey: "my-gemini-key", clientOptions: options);

            Client.ResetExperimentalWarningsForTesting();
            Trace.Listeners.Add(listener);
            try
            {
                Assert.IsNotNull(client.Interactions);
                Assert.IsNotNull(client.Webhooks);
                Assert.IsNotNull(client.Voices);

                var warnings = listener.Events.Where(e => e.EventType == TraceEventType.Warning).ToList();
                Assert.AreEqual(
                    0,
                    warnings.Count,
                    $"Expected no warnings for Interactions, Webhooks, or Voices, but got: {string.Join("; ", warnings.Select(w => w.Message))}");
            }
            finally
            {
                Trace.Listeners.Remove(listener);
                Client.ResetExperimentalWarningsForTesting();
            }
        }
    }
}

