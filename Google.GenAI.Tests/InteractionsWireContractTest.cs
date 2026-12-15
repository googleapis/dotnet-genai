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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Credentials;
using Google.GenAI.Interactions.Models.Environments;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils.Json;
using ClientOptions = Google.GenAI.Types.ClientOptions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

/// <summary>
/// Pins the JSON wire shape of Interactions models whose shape is decided by the generator: additional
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

    [TestMethod]
    public async Task RenamedBclCollisionTypes_PreserveWireNamesAndUnqualifiedBclTypes()
    {
        // Compile-time regression guard: importing Models.Interactions, Models.Environments,
        // and Models.Credentials alongside System and System.Threading.Tasks must not shadow
        // Environment, Task, or Type.
        await Task.CompletedTask;
        Assert.IsFalse(string.IsNullOrEmpty(Environment.NewLine));
        Type envResourceType = typeof(EnvironmentResource);
        Assert.AreEqual(nameof(EnvironmentResource), envResourceType.Name);

        var video = new VideoConfig { Task = VideoGenerationTask.TextToVideo };
        string videoJson = JsonSerialization.Serialize(video);
        JsonAssert.AreEqual("""{"task":"text_to_video"}""", videoJson);
        var roundTrippedVideo = JsonSerialization.Deserialize<VideoConfig>(videoJson);
        Assert.AreEqual(VideoGenerationTask.TextToVideo, roundTrippedVideo?.Task);

        InteractionEnvironment environment = new EnvironmentConfig { EnvironmentId = "env-1" };
        string environmentJson = JsonSerialization.Serialize(environment);
        JsonAssert.AreEqual("""{"environment_id":"env-1","type":"remote"}""", environmentJson);
        var roundTrippedEnvironment = JsonSerialization.Deserialize<InteractionEnvironment>(environmentJson);
        Assert.AreEqual(InteractionEnvironmentType.EnvironmentConfig, roundTrippedEnvironment?.Type);
        Assert.AreEqual("env-1", roundTrippedEnvironment?.EnvironmentConfig?.EnvironmentId);
        Assert.AreEqual("remote", roundTrippedEnvironment?.EnvironmentConfig?.Type);

        var envResource = new EnvironmentResource { Id = "env-1" };
        string envResourceJson = JsonSerialization.Serialize(envResource);
        JsonAssert.AreEqual("""{"id":"env-1"}""", envResourceJson);
        var roundTrippedEnvResource = JsonSerialization.Deserialize<EnvironmentResource>(envResourceJson);
        Assert.AreEqual("env-1", roundTrippedEnvResource?.Id);

        var envFile = new EnvironmentFile { Name = "main.py", Type = EnvironmentFileType.File };
        string envFileJson = JsonSerialization.Serialize(envFile);
        JsonAssert.AreEqual("""{"name":"main.py","type":"file"}""", envFileJson);
        var roundTrippedEnvFile = JsonSerialization.Deserialize<EnvironmentFile>(envFileJson);
        Assert.AreEqual(EnvironmentFileType.File, roundTrippedEnvFile?.Type);

        var credential = new Credential { Id = "cred-1", Type = CredentialType.BearerToken };
        string credentialJson = JsonSerialization.Serialize(credential);
        JsonAssert.AreEqual("""{"id":"cred-1","type":"bearer_token"}""", credentialJson);
        var roundTrippedCredential = JsonSerialization.Deserialize<Credential>(credentialJson);
        Assert.AreEqual(CredentialType.BearerToken, roundTrippedCredential?.Type);
    }

    [TestMethod]
    public void InteractionsModels_DoNotCollideWithImplicitUsingsBclTypes()
    {
        var implicitUsingNamespaces = new HashSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.IO",
            "System.Linq",
            "System.Net.Http",
            "System.Threading",
            "System.Threading.Tasks",
            "System.Collections.Generic",
        };

        var bclAssemblies = new HashSet<Assembly>
        {
            typeof(object).Assembly,
            typeof(Stream).Assembly,
            typeof(Enumerable).Assembly,
            typeof(HttpClient).Assembly,
            typeof(CancellationToken).Assembly,
            typeof(Task).Assembly,
            typeof(List<>).Assembly,
        };
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            string? assemblyName = assembly.GetName().Name;
            if (assemblyName != null &&
                (assemblyName.Equals("mscorlib", StringComparison.Ordinal) ||
                 assemblyName.Equals("netstandard", StringComparison.Ordinal) ||
                 assemblyName.Equals("System", StringComparison.Ordinal) ||
                 assemblyName.StartsWith("System.", StringComparison.Ordinal)))
            {
                bclAssemblies.Add(assembly);
            }
        }

        static string StripGenericArity(string name)
        {
            int tick = name.IndexOf('`');
            return tick >= 0 ? name.Substring(0, tick) : name;
        }

        var bclTypesByName = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var assembly in bclAssemblies)
        {
            foreach (var bclType in assembly.GetExportedTypes())
            {
                if (bclType.IsNested || bclType.Namespace == null ||
                    !implicitUsingNamespaces.Contains(bclType.Namespace))
                {
                    continue;
                }
                string simpleName = StripGenericArity(bclType.Name);
                if (!bclTypesByName.TryGetValue(simpleName, out var fullNames))
                {
                    fullNames = new List<string>();
                    bclTypesByName[simpleName] = fullNames;
                }
                if (bclType.FullName != null && !fullNames.Contains(bclType.FullName))
                {
                    fullNames.Add(bclType.FullName);
                }
            }
        }

        var collisions = new List<string>();
        foreach (var modelType in typeof(Client).Assembly.GetExportedTypes())
        {
            if (modelType.IsNested || modelType.Namespace == null ||
                !modelType.Namespace.StartsWith("Google.GenAI.Interactions.Models", StringComparison.Ordinal))
            {
                continue;
            }
            string simpleName = StripGenericArity(modelType.Name);
            if (bclTypesByName.TryGetValue(simpleName, out var bclFullNames))
            {
                foreach (var bclFullName in bclFullNames)
                {
                    collisions.Add($"{modelType.FullName} <-> {bclFullName}");
                }
            }
        }

        collisions.Sort(StringComparer.Ordinal);
        Assert.AreEqual(
            0,
            collisions.Count,
            "Found Interactions model types whose unqualified names collide with .NET ImplicitUsings BCL types:\n" +
            string.Join("\n", collisions));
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
