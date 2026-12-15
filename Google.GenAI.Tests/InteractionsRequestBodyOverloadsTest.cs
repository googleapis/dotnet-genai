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
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions;
using Google.GenAI.Interactions.Models.Components;
using Google.GenAI.Interactions.Models.Credentials;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils;
using Google.GenAI.Types;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsRequestBodyOverloadsTest
{
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Handler { get; set; } = default!;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Handler(request);
    }

    private static (Client Client, FakeHttpMessageHandler Handler) CreateTestClient()
    {
        var handler = new FakeHttpMessageHandler();
        var httpClient = new HttpClient(handler);
        var options = new ClientOptions { HttpClientFactory = () => httpClient };
        var client = new Client(vertexAI: false, apiKey: "test-api-key", clientOptions: options);
        return (client, handler);
    }

    [TestMethod]
    public void InterfaceAndClass_ExposeExplicitVariantOverloads()
    {
        var interfaceCreateOverloads = typeof(IInteractions)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == nameof(IInteractions.CreateAsync))
            .Select(m => m.GetParameters()[0].ParameterType)
            .ToList();

        CollectionAssert.AreEquivalent(
            new[]
            {
                typeof(CreateInteractionRequestBody),
                typeof(CreateModelInteraction),
                typeof(CreateAgentInteraction),
            },
            interfaceCreateOverloads);

        var classCreateOverloads = typeof(Interactions.Interactions)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == nameof(Interactions.Interactions.CreateAsync))
            .Select(m => m.GetParameters()[0].ParameterType)
            .ToList();

        CollectionAssert.AreEquivalent(
            new[]
            {
                typeof(CreateInteractionRequestBody),
                typeof(CreateModelInteraction),
                typeof(CreateAgentInteraction),
            },
            classCreateOverloads);
    }

    [TestMethod]
    public async Task CreateAsync_ModelInteractionOverload_ForwardsPayloadAndOptions()
    {
        var (client, handler) = CreateTestClient();
        string? capturedBodyJson = null;
        string? capturedUri = null;

        handler.Handler = async req =>
        {
            capturedUri = req.RequestUri?.AbsoluteUri;
            capturedBodyJson = req.Content != null ? await req.Content.ReadAsStringAsync() : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"inter_1\",\"status\":\"completed\"}", Encoding.UTF8, "application/json"),
            };
        };

        // Resolves to the CreateModelInteraction overload even with the CreateInteractionRequestBody
        // implicit conversion operators present, and forwards the continuation options.
        var response = await client.Interactions.CreateAsync(
            createModelInteraction: new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "What is 1+1?",
            },
            options: new CreateInteractionOptions
            {
                ApiVersion = "v1alpha",
                AutomaticContinuation = false,
                Timeout = TimeSpan.FromSeconds(30),
            });

        Assert.IsNotNull(response.Interaction);
        Assert.AreEqual("inter_1", response.Interaction.Id);
        Assert.AreEqual("https://generativelanguage.googleapis.com/v1alpha/interactions", capturedUri);
        Assert.IsNotNull(capturedBodyJson);

        var parsed = JsonNode.Parse(capturedBodyJson)!;
        Assert.AreEqual("gemini-2.5-flash", parsed["model"]?.GetValue<string>());
        Assert.AreEqual("What is 1+1?", parsed["input"]?.GetValue<string>());
    }

    [TestMethod]
    public async Task CreateAsync_AgentInteractionOverload_ForwardsPayload()
    {
        var (client, handler) = CreateTestClient();
        string? capturedBodyJson = null;

        handler.Handler = async req =>
        {
            capturedBodyJson = req.Content != null ? await req.Content.ReadAsStringAsync() : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"inter_agent_1\",\"status\":\"in_progress\"}", Encoding.UTF8, "application/json"),
            };
        };

        IInteractions interactions = client.Interactions;
        var response = await interactions.CreateAsync(
            createAgentInteraction: new CreateAgentInteraction
            {
                Agent = AgentOption.DeepResearchPreview042026,
                Input = "Summarize recent compiler advances.",
            });

        Assert.IsNotNull(response.Interaction);
        Assert.AreEqual("inter_agent_1", response.Interaction.Id);
        Assert.IsNotNull(capturedBodyJson);

        var parsed = JsonNode.Parse(capturedBodyJson)!;
        Assert.AreEqual("deep-research-preview-04-2026", parsed["agent"]?.GetValue<string>());
        Assert.AreEqual("Summarize recent compiler advances.", parsed["input"]?.GetValue<string>());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CreateAsync_VariantOverloadForwardsAutomaticContinuation(bool agent)
    {
        var (testClient, handler) = CreateTestClient();
        using var client = testClient;
        int requests = 0;
        using var wireResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"inter_1\",\"status\":\"in_progress\"}", Encoding.UTF8, "application/json"),
        };
        handler.Handler = _ =>
        {
            requests++;
            return Task.FromResult(wireResponse);
        };

        IInteractions interactions = client.Interactions;
        var error = await Assert.ThrowsExceptionAsync<ArgumentException>(() => agent
            ? interactions.CreateAsync(
                createAgentInteraction: new CreateAgentInteraction
                {
                    Agent = AgentOption.DeepResearchPreview042026,
                    Input = "Hello",
                    Background = true,
                },
                options: new CreateInteractionOptions { AutomaticContinuation = false })
            : interactions.CreateAsync(
                createModelInteraction: new CreateModelInteraction
                {
                    Model = "gemini-2.5-flash",
                    Input = "Hello",
                    Background = true,
                },
                options: new CreateInteractionOptions { AutomaticContinuation = false }));

        Assert.AreEqual("options", error.ParamName);
        Assert.AreEqual(0, requests);
    }

    [TestMethod]
    public async Task CreateAsync_NullVariant_ThrowsArgumentNullExceptionWithVariantParamName()
    {
        var (client, _) = CreateTestClient();

        var modelEx = await Assert.ThrowsExceptionAsync<ArgumentNullException>(
            () => client.Interactions.CreateAsync((CreateModelInteraction)null!));
        Assert.AreEqual("createModelInteraction", modelEx.ParamName);

        var agentEx = await Assert.ThrowsExceptionAsync<ArgumentNullException>(
            () => client.Interactions.CreateAsync((CreateAgentInteraction)null!));
        Assert.AreEqual("createAgentInteraction", agentEx.ParamName);
    }

    private sealed class DelegatingInteractionsHttpClient : GenAIHttpClient
    {
        private readonly HttpClient _customClient;

        public DelegatingInteractionsHttpClient(HttpMessageHandler handler)
        {
            _customClient = new HttpClient(handler);
        }

        public override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken = default) =>
            _customClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
    }

    [TestMethod]
    public async Task Credentials_NamedRefUnionOverloads_ForwardPayloads()
    {
        var handler = new FakeHttpMessageHandler();
        var interactionsClient = new GenAI.Interactions.GenAI(
            security: new Security { ApiKey = "test-api-key" },
            client: new DelegatingInteractionsHttpClient(handler));
        var capturedBodies = new List<(string Method, string? Uri, string? Body)>();

        handler.Handler = async req =>
        {
            var body = req.Content != null ? await req.Content.ReadAsStringAsync() : null;
            capturedBodies.Add((req.Method.Method, req.RequestUri?.AbsoluteUri, body));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"name\":\"credentials/my-cred\"}", Encoding.UTF8, "application/json"),
            };
        };

        await interactionsClient.Credentials.CreateAsync(
            bearerToken: new HttpBearerConfig
            {
                Id = "my-cred",
                Token = "secret-token",
            });

        await interactionsClient.Credentials.UpdateAsync(
            id: "my-cred",
            bearerToken: new HttpBearerUpdateConfig
            {
                Prefix = "Token",
            },
            options: new UpdateCredentialOptions { UpdateMask = "prefix" });

        Assert.AreEqual(2, capturedBodies.Count);
        Assert.AreEqual("POST", capturedBodies[0].Method);
        Assert.IsNotNull(capturedBodies[0].Body);
        Assert.AreEqual("my-cred", JsonNode.Parse(capturedBodies[0].Body!)!["id"]?.GetValue<string>());

        Assert.AreEqual("PATCH", capturedBodies[1].Method);
        Assert.IsNotNull(capturedBodies[1].Body);
        Assert.AreEqual("Token", JsonNode.Parse(capturedBodies[1].Body!)!["prefix"]?.GetValue<string>());
        StringAssert.EndsWith(capturedBodies[1].Uri, "/credentials/my-cred?update_mask=prefix");
    }

    [TestMethod]
    public async Task GetAsync_ForwardsOptions()
    {
        var (client, handler) = CreateTestClient();
        var uris = new List<string?>();
        handler.Handler = req =>
        {
            uris.Add(req.RequestUri?.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            });
        };

        Exception? error = null;
        try
        {
            await client.Interactions.GetAsync(
                "inter_1",
                new GetInteractionByIdOptions
                {
                    ApiVersion = "v1alpha",
                    IncludeInput = true,
                    RetryConfig = new global::Google.GenAI.Interactions.Utils.Retries.RetryConfig(global::Google.GenAI.Interactions.Utils.Retries.RetryConfig.RetryStrategy.NONE),
                });
        }
        catch (Exception e)
        {
            error = e;
        }

        Assert.IsNotNull(error);
        Assert.AreEqual(1, uris.Count);
        StringAssert.EndsWith(uris[0], "/v1alpha/interactions/inter_1?include_input=true");
    }

    [TestMethod]
    public async Task PositionalVariantCalls_ResolveCleanlyAlongsideUnionImplicitConversions()
    {
        var (client, handler) = CreateTestClient();
        var interactionsClient = new GenAI.Interactions.GenAI(
            security: new Security { ApiKey = "test-api-key" },
            client: new DelegatingInteractionsHttpClient(handler));
        var capturedBodies = new List<string?>();

        handler.Handler = async req =>
        {
            capturedBodies.Add(req.Content != null ? await req.Content.ReadAsStringAsync() : null);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"inter_pos_1\",\"status\":\"completed\",\"name\":\"credentials/c1\"}", Encoding.UTF8, "application/json"),
            };
        };

        // Positional calls exercise C# overload resolution directly when both the variant overload
        // and the union's implicit conversion operator are in scope.
        await client.Interactions.CreateAsync(
            new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = new List<Step>
                {
                    new UserInputStep { Content = new List<Interactions.Models.Interactions.Content> { "Hello" } },
                },
            },
            options: new CreateInteractionOptions { AutomaticContinuation = false });
        await interactionsClient.Credentials.CreateAsync(new HttpBearerConfig { Id = "c1", Token = "tok" });
        await interactionsClient.Credentials.UpdateAsync("c1", new HttpBearerUpdateConfig { Prefix = "Bearer" });

        Assert.AreEqual(3, capturedBodies.Count);
        Assert.AreEqual("Hello", JsonNode.Parse(capturedBodies[0]!)!["input"]?[0]?["content"]?[0]?["text"]?.GetValue<string>());
        Assert.AreEqual("c1", JsonNode.Parse(capturedBodies[1]!)!["id"]?.GetValue<string>());
        Assert.AreEqual("Bearer", JsonNode.Parse(capturedBodies[2]!)!["prefix"]?.GetValue<string>());
    }

    [TestMethod]
    public async Task Cuj_OverwrappingReview_StructuredOutputModelOverload()
    {
        var (client, handler) = CreateTestClient();
        string? capturedBodyJson = null;

        handler.Handler = async req =>
        {
            capturedBodyJson = req.Content != null ? await req.Content.ReadAsStringAsync() : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"inter_cuj_2c\",\"status\":\"completed\"}", Encoding.UTF8, "application/json"),
            };
        };

        var format = new Dictionary<string, object>
        {
            ["type"] = "array",
            ["description"] = "A list of colors",
        };

#pragma warning disable CS0618 // ResponseMimeType is marked obsolete in favor of ResponseFormat, but still part of the 2C CUJ
        var parameters = new CreateModelInteraction
        {
            Model = "gemini-2.5-flash",
            Input = "Which are the colors of a rainbow",
            ResponseMimeType = "application/json",
            ResponseFormat = format,
        };
#pragma warning restore CS0618

        var response = await client.Interactions.CreateAsync(parameters);

        Assert.AreEqual("inter_cuj_2c", response.Interaction?.Id);
        Assert.IsNotNull(capturedBodyJson);

        var parsed = JsonNode.Parse(capturedBodyJson)!;
        Assert.AreEqual("gemini-2.5-flash", parsed["model"]?.GetValue<string>());
        Assert.AreEqual("Which are the colors of a rainbow", parsed["input"]?.GetValue<string>());
        Assert.AreEqual("application/json", parsed["response_mime_type"]?.GetValue<string>());
        Assert.AreEqual("array", parsed["response_format"]?["type"]?.GetValue<string>());
        Assert.AreEqual("A list of colors", parsed["response_format"]?["description"]?.GetValue<string>());
    }
}
