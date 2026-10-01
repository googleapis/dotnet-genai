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
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils.Json;
using ClientOptions = Google.GenAI.Types.ClientOptions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests;

/// <summary>
/// Pins the JSON wire shape of Gaos models whose shape is decided by the generator: additional
/// properties are properties of the model's own JSON object, and an undiscriminated union picks
/// the member whose constant <c>type</c> matches.
/// </summary>
[TestClass]
public class InteractionsWireContractTest
{
    private const string NestedValue = """{"search":{"depth":[1,{"k":"v"}]}}""";

    private const string FlatDynamicAgentConfig =
        """{"limit":3,"note":null,"tools":{"search":{"depth":[1,{"k":"v"}]}},"type":"dynamic"}""";

    [TestMethod]
    public void DynamicAgentConfig_WritesAdditionalPropertiesFlat()
    {
        var config = new DynamicAgentConfig
        {
            AdditionalProperties = new Dictionary<string, JsonElement>
            {
                ["tools"] = Element(NestedValue),
                ["note"] = Element("null"),
                ["limit"] = Element("3"),
            },
        };

        JsonAssert.AreEqual(FlatDynamicAgentConfig, JsonSerialization.Serialize(config));
        JsonAssert.AreEqual("""{"type":"dynamic"}""", JsonSerialization.Serialize(new DynamicAgentConfig()));
    }

    [TestMethod]
    public void DynamicAgentConfig_ReadsFlatAdditionalProperties()
    {
        var config = JsonSerialization.Deserialize<DynamicAgentConfig>(FlatDynamicAgentConfig);

        AssertFlatAdditionalProperties(config);
    }

    [TestMethod]
    public void DynamicAgentConfig_DeclaredKeysAreNotAdditionalProperties()
    {
        var config = new DynamicAgentConfig
        {
            AdditionalProperties = new Dictionary<string, JsonElement>
            {
                ["type"] = Element("\"custom\""),
                ["TYPE"] = Element("\"custom\""),
                ["limit"] = Element("3"),
            },
        };
        string written = JsonSerialization.Serialize(config);
        using var document = JsonDocument.Parse(written);
        Assert.AreEqual(1, document.RootElement.EnumerateObject().Count(
            property => property.Name.Equals("type", StringComparison.OrdinalIgnoreCase)), written);
        JsonAssert.AreEqual("""{"type":"dynamic","limit":3}""", written);

        var read = JsonSerialization.Deserialize<DynamicAgentConfig>(
            """{"type":"dynamic","Type":"custom","TYPE":1,"limit":3}""");
        Assert.IsNotNull(read?.AdditionalProperties);
        CollectionAssert.AreEqual(new[] { "limit" }, new List<string>(read.AdditionalProperties.Keys));
    }

    [TestMethod]
    public void AgentConfigUnions_KeepAdditionalPropertiesFlat()
    {
        var read = JsonSerialization.Deserialize<InteractionAgentConfig>(FlatDynamicAgentConfig);
        Assert.IsNotNull(read);
        Assert.AreEqual(InteractionAgentConfigType.Dynamic, read.Type);
        AssertFlatAdditionalProperties(read.DynamicAgentConfig);

        var written = JsonSerialization.Serialize(
            CreateAgentInteractionAgentConfig.CreateDynamic(read.DynamicAgentConfig!));
        JsonAssert.AreEqual(FlatDynamicAgentConfig, written);
    }

    [TestMethod]
    public async Task Create_SendsAndReadsFlatAdditionalProperties()
    {
        // No "status": the response fails strict validation and is read leniently.
        var handler = new RecordingHttpMessageHandler(
            $$"""{"id":"interaction-1","agent":"test-agent","agent_config":{{FlatDynamicAgentConfig}}}""");
        var httpClient = new HttpClient(handler);
        var client = new Client(
            vertexAI: false, apiKey: "test-key", clientOptions: new ClientOptions { HttpClientFactory = () => httpClient });

        var response = await client.Interactions.CreateAsync(
            CreateInteractionRequestBody.CreateCreateAgentInteraction(new CreateAgentInteraction
            {
                Agent = "test-agent",
                Input = "hello",
                AgentConfig = CreateAgentInteractionAgentConfig.CreateDynamic(
                    JsonSerialization.Deserialize<DynamicAgentConfig>(FlatDynamicAgentConfig)!),
            }));

        using var request = JsonDocument.Parse(handler.RequestBody);
        JsonAssert.AreEqual(FlatDynamicAgentConfig, request.RootElement.GetProperty("agent_config").GetRawText());
        Assert.IsNotNull(response.Interaction);
        Assert.IsNull(response.Interaction.Status);
        AssertFlatAdditionalProperties(response.Interaction.AgentConfig?.DynamicAgentConfig);
    }

    [DataTestMethod]
    [DataRow("""{"type":"audio"}""", "AudioResponseFormat")]
    [DataRow("""{"type":"image"}""", "ImageResponseFormat")]
    [DataRow("""{"type":"text"}""", "TextResponseFormat")]
    [DataRow("""{"type":"video"}""", "VideoResponseFormat")]
    [DataRow("""{"type":"audio","schema":{"type":"object"}}""", "AudioResponseFormat")]
    [DataRow("""{"type":"text","mime_type":"application/json","schema":{"type":"object"}}""", "TextResponseFormat")]
    public void ResponseFormat_SelectsTheMemberWithTheMatchingType(string json, string member)
    {
        var format = JsonSerialization.Deserialize<ResponseFormat>(json);

        Assert.IsNotNull(format);
        Assert.AreEqual(member, format.Type.Value);
        Assert.AreEqual(format.AudioResponseFormat != null, member == "AudioResponseFormat");
        Assert.AreEqual(format.ImageResponseFormat != null, member == "ImageResponseFormat");
        Assert.AreEqual(format.TextResponseFormat != null, member == "TextResponseFormat");
        Assert.AreEqual(format.VideoResponseFormat != null, member == "VideoResponseFormat");
        Assert.IsNull(format.MapOfAny);
        JsonAssert.AreEqual(json, JsonSerialization.Serialize(format));
    }

    [TestMethod]
    public void ResponseFormat_RejectsTypedMembersForAnotherType()
    {
        const string json = """{"type":"future","mime_type":"text/plain","schema":{"type":"object"}}""";

        var format = JsonSerialization.Deserialize<ResponseFormat>(json);

        Assert.IsNotNull(format);
        Assert.AreEqual(ResponseFormatType.MapOfAny, format.Type);
        Assert.IsNull(format.TextResponseFormat);
        Assert.IsNotNull(format.MapOfAny);
        JsonAssert.AreEqual(json, JsonSerialization.Serialize(format));
    }

    private static void AssertFlatAdditionalProperties(DynamicAgentConfig? config)
    {
        Assert.IsNotNull(config?.AdditionalProperties);
        var additional = config.AdditionalProperties;
        CollectionAssert.AreEquivalent(new[] { "tools", "note", "limit" }, new List<string>(additional.Keys));
        JsonAssert.AreEqual(NestedValue, additional["tools"].GetRawText());
        Assert.AreEqual(JsonValueKind.Null, additional["note"].ValueKind);
        Assert.AreEqual(3, additional["limit"].GetInt32());
    }

    private static JsonElement Element(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class RecordingHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _responseBody;

        public RecordingHttpMessageHandler(string responseBody)
        {
            _responseBody = responseBody;
        }

        public string RequestBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}
