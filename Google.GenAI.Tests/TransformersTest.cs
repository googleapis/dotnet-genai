/*
 * Copyright 2025 Google LLC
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

using Google.GenAI.Types;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Nodes;

namespace Google.GenAI.Tests
{
    [TestClass]
    public class TransformersTest
    {
        private ApiClient vertexClient = new HttpApiClient(vertexAI: true, project: "test-project", location: "test-location");
        private ApiClient geminiClient = new HttpApiClient(vertexAI: false, apiKey: "test-api-key");

        [TestMethod]
        public void GetResourceName_Vertex_FullResourceName()
        {
            string resourceName = "projects/test-project/locations/test-location/cachedContents/123";
            string result = Transformers.GetResourceName(vertexClient, resourceName, "cachedContents");
            Assert.AreEqual(resourceName, result);
        }

        [TestMethod]
        public void GetResourceName_Vertex_LocationsName()
        {
            string resourceName = "locations/test-location/cachedContents/123";
            string result = Transformers.GetResourceName(vertexClient, resourceName, "cachedContents");
            Assert.AreEqual("projects/test-project/locations/test-location/cachedContents/123", result);
        }

        [TestMethod]
        public void GetResourceName_Vertex_PrefixAndId()
        {
            string resourceName = "cachedContents/123";
            string result = Transformers.GetResourceName(vertexClient, resourceName, "cachedContents");
            Assert.AreEqual("projects/test-project/locations/test-location/cachedContents/123", result);
        }

        [TestMethod]
        public void GetResourceName_Vertex_IdOnly()
        {
            string resourceName = "123";
            string result = Transformers.GetResourceName(vertexClient, resourceName, "cachedContents");
            Assert.AreEqual("projects/test-project/locations/test-location/cachedContents/123", result);
        }

        [TestMethod]
        public void GetResourceName_Gemini_FullResourceName()
        {
            string resourceName = "cachedContents/123";
            string result = Transformers.GetResourceName(geminiClient, resourceName, "cachedContents");
            Assert.AreEqual(resourceName, result);
        }

        [TestMethod]
        public void GetResourceName_Gemini_IdOnly()
        {
            string resourceName = "123";
            string result = Transformers.GetResourceName(geminiClient, resourceName, "cachedContents");
            Assert.AreEqual("cachedContents/123", result);
        }

        [TestMethod]
        public void TModelsUrl_Vertex_BaseModelsNull()
        {
            var result = Transformers.TModelsUrl(vertexClient, null);
            Assert.AreEqual("publishers/google/models", result);
        }

        [TestMethod]
        public void TModelsUrl_Vertex_BaseModelsTrue()
        {
            var result = Transformers.TModelsUrl(vertexClient, JsonValue.Create(true));
            Assert.AreEqual("publishers/google/models", result);
        }

        [TestMethod]
        public void TModelsUrl_Vertex_BaseModelsFalse()
        {
            var result = Transformers.TModelsUrl(vertexClient, JsonValue.Create(false));
            Assert.AreEqual("models", result);
        }

        [TestMethod]
        public void TModelsUrl_Gemini_BaseModelsNull()
        {
            var result = Transformers.TModelsUrl(geminiClient, null);
            Assert.AreEqual("models", result);
        }

        [TestMethod]
        public void TModelsUrl_Gemini_BaseModelsTrue()
        {
            var result = Transformers.TModelsUrl(geminiClient, JsonValue.Create(true));
            Assert.AreEqual("models", result);
        }

        [TestMethod]
        public void TModelsUrl_Gemini_BaseModelsFalse()
        {
            var result = Transformers.TModelsUrl(geminiClient, JsonValue.Create(false));
            Assert.AreEqual("tunedModels", result);
        }

        [TestMethod]
        public void TSchema_PopulatesPropertyOrdering()
        {
            var schema = new Schema
            {
                Type = Google.GenAI.Types.Type.Object,
                Properties = new Dictionary<string, Schema>
                {
                    { "companyName", new Schema { Type = Google.GenAI.Types.Type.String } },
                    { "companyShortName", new Schema { Type = Google.GenAI.Types.Type.String } },
                    { "person", new Schema {
                        Type = Google.GenAI.Types.Type.Object,
                        Properties = new Dictionary<string, Schema>
                        {
                            { "firstName", new Schema { Type = Google.GenAI.Types.Type.String } },
                            { "lastName", new Schema { Type = Google.GenAI.Types.Type.String } },
                            { "gender", new Schema { Type = Google.GenAI.Types.Type.String } }
                        }
                    } }
                }
            };

            var processed = Transformers.TSchema(schema);
            Assert.IsNotNull(processed);
            Assert.IsNotNull(processed.PropertyOrdering);
            CollectionAssert.AreEqual(new List<string> { "companyName", "companyShortName", "person" }, processed.PropertyOrdering);

            Assert.IsNotNull(processed.Properties["person"].PropertyOrdering);
            CollectionAssert.AreEqual(new List<string> { "firstName", "lastName", "gender" }, processed.Properties["person"].PropertyOrdering);
        }

        [TestMethod]
        public void TJsonSchema_PopulatesPropertyOrdering()
        {
            string schemaString = @"
            {
                ""type"": ""object"",
                ""properties"": {
                    ""companyName"": { ""type"": ""string"" },
                    ""companyShortName"": { ""type"": ""string"" },
                    ""person"": {
                        ""type"": ""object"",
                        ""properties"": {
                            ""firstName"": { ""type"": ""string"" },
                            ""lastName"": { ""type"": ""string"" },
                            ""gender"": { ""type"": ""string"" }
                        }
                    }
                }
            }";

            var jsonNode = JsonNode.Parse(schemaString);
            var processed = Transformers.TJsonSchema(jsonNode) as JsonObject;

            Assert.IsNotNull(processed);
            Assert.IsNotNull(processed["propertyOrdering"]);
            var rootOrdering = processed["propertyOrdering"].AsArray();
            Assert.AreEqual(3, rootOrdering.Count);
            Assert.AreEqual("companyName", rootOrdering[0].ToString());
            Assert.AreEqual("companyShortName", rootOrdering[1].ToString());
            Assert.AreEqual("person", rootOrdering[2].ToString());

            var personObj = processed["properties"]["person"].AsObject();
            Assert.IsNotNull(personObj["propertyOrdering"]);
            var personOrdering = personObj["propertyOrdering"].AsArray();
            Assert.AreEqual(3, personOrdering.Count);
            Assert.AreEqual("firstName", personOrdering[0].ToString());
            Assert.AreEqual("lastName", personOrdering[1].ToString());
            Assert.AreEqual("gender", personOrdering[2].ToString());
        }

        [TestMethod]
        public void TSchema_PopulatesPropertyOrderingForJsonNode()
        {
            string schemaString = @"
            {
                ""type"": ""object"",
                ""properties"": {
                    ""companyName"": { ""type"": ""string"" },
                    ""companyShortName"": { ""type"": ""string"" },
                    ""person"": {
                        ""type"": ""object"",
                        ""properties"": {
                            ""firstName"": { ""type"": ""string"" },
                            ""lastName"": { ""type"": ""string"" },
                            ""gender"": { ""type"": ""string"" }
                        }
                    }
                }
            }";

            var jsonNode = JsonNode.Parse(schemaString);
            var processed = Transformers.TSchema(jsonNode);

            Assert.IsNotNull(processed);
            Assert.IsNotNull(processed.PropertyOrdering);
            CollectionAssert.AreEqual(new List<string> { "companyName", "companyShortName", "person" }, processed.PropertyOrdering);

            Assert.IsNotNull(processed.Properties["person"].PropertyOrdering);
            CollectionAssert.AreEqual(new List<string> { "firstName", "lastName", "gender" }, processed.Properties["person"].PropertyOrdering);
        }

        [TestMethod]
        public void TSchema_HandlesCircularReferences()
        {
            var schema = new Schema
            {
                Type = Google.GenAI.Types.Type.Object,
                Properties = new Dictionary<string, Schema>()
            };

            // Create a circular reference by assigning the schema as a property of itself
            schema.Properties.Add("self", schema);

            // This should safely process without throwing a StackOverflowException
            var processed = Transformers.TSchema(schema);

            Assert.IsNotNull(processed);
        }

        [TestMethod]
        public void CreateStringNode_ReturnsValidJsonNode()
        {
            var node = Transformers.CreateStringNode("test-value");
            Assert.IsNotNull(node);
            Assert.AreEqual("test-value", node.GetValue<string>());
        }

        [TestMethod]
        public void TTuningJobStatus_MapsStatusesCorrectly()
        {
            Assert.AreEqual("JOB_STATE_SUCCEEDED", Transformers.TTuningJobStatus(Transformers.CreateStringNode("ACTIVE")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_RUNNING", Transformers.TTuningJobStatus(Transformers.CreateStringNode("CREATING")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_FAILED", Transformers.TTuningJobStatus(Transformers.CreateStringNode("FAILED")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_UNSPECIFIED", Transformers.TTuningJobStatus(Transformers.CreateStringNode("STATE_UNSPECIFIED")).GetValue<string>());

            var unknown = Transformers.CreateStringNode("UNKNOWN_STATUS");
            Assert.AreSame(unknown, Transformers.TTuningJobStatus(unknown));
        }

        [TestMethod]
        public void TBatchJobName_Gemini_ReturnsLastSegment()
        {
            var node = Transformers.CreateStringNode("batches/12345");
            var result = Transformers.TBatchJobName(geminiClient, node);
            Assert.AreEqual("12345", result.GetValue<string>());
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentException))]
        public void TBatchJobName_Gemini_InvalidName_Throws()
        {
            var node = Transformers.CreateStringNode("invalid/name/format");
            Transformers.TBatchJobName(geminiClient, node);
        }

        [TestMethod]
        public void TBatchJobName_Vertex_ReturnsLastSegmentOrDigits()
        {
            var node = Transformers.CreateStringNode("projects/test-project/locations/test-location/batchPredictionJobs/67890");
            var result = Transformers.TBatchJobName(vertexClient, node);
            Assert.AreEqual("67890", result.GetValue<string>());

            var digitsOnly = Transformers.CreateStringNode("123456");
            var digitsResult = Transformers.TBatchJobName(vertexClient, digitsOnly);
            Assert.AreEqual("123456", digitsResult.GetValue<string>());
        }

        [TestMethod]
        public void TJobState_MapsStatesCorrectly()
        {
            Assert.AreEqual("JOB_STATE_UNSPECIFIED", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_UNSPECIFIED")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_PENDING", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_PENDING")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_RUNNING", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_RUNNING")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_SUCCEEDED", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_SUCCEEDED")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_FAILED", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_FAILED")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_CANCELLED", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_CANCELLED")).GetValue<string>());
            Assert.AreEqual("JOB_STATE_EXPIRED", Transformers.TJobState(Transformers.CreateStringNode("BATCH_STATE_EXPIRED")).GetValue<string>());

            var unknown = Transformers.CreateStringNode("UNKNOWN_STATE");
            Assert.AreSame(unknown, Transformers.TJobState(unknown));
        }

        [TestMethod]
        public void TIsVertexEmbedContentModel_RoutesGeminiAndMaasByModelId()
        {
            Assert.IsTrue(Transformers.TIsVertexEmbedContentModel("gemini-embedding-001"));
            Assert.IsTrue(Transformers.TIsVertexEmbedContentModel("gemini-embedding-2"));
            Assert.IsTrue(Transformers.TIsVertexEmbedContentModel("publishers/intfloat/models/multilingual-e5-large-instruct-maas"));
            Assert.IsFalse(Transformers.TIsVertexEmbedContentModel("text-embedding-005"));
            Assert.IsFalse(Transformers.TIsVertexEmbedContentModel("text-embedding-004"));
            Assert.IsFalse(Transformers.TIsVertexEmbedContentModel("textembedding-gecko@003"));
            Assert.IsFalse(Transformers.TIsVertexEmbedContentModel(
                "projects/my-gemini-app/locations/us-central1/publishers/google/models/text-embedding-005"));
            Assert.IsFalse(Transformers.TIsVertexEmbedContentModel(
                "projects/my-gemini-app/locations/us-central1/endpoints/12345"));
            Assert.IsTrue(Transformers.TIsVertexMaasModel(
                "publishers/intfloat/models/multilingual-e5-large-instruct-maas"));
            Assert.IsFalse(Transformers.TIsVertexMaasModel("gemini-embedding-001"));
            Assert.IsFalse(Transformers.TIsVertexMaasModel(
                "projects/my-maas-app/locations/us-central1/publishers/google/models/gemini-embedding-001"));
        }

        [TestMethod]
        public void TFileName_ValidInputs()
        {
            Assert.IsNull(Transformers.TFileName(null));
            Assert.AreEqual("abc123", Transformers.TFileName("abc123"));
            Assert.AreEqual("abc123", Transformers.TFileName("files/abc123"));
            Assert.AreEqual(
                "abc123",
                Transformers.TFileName("https://generativelanguage.googleapis.com/v1beta/files/abc123:download?alt=media"));
        }

        [TestMethod]
        public void TFileName_RejectsPathTraversalAndInjection()
        {
            string[] invalidNames = new[]
            {
                "",
                "files/",
                "../models",
                "files/../models",
                "files/a/b",
                "a/b",
                "..",
                ".",
                "..;x",
                "abc?foo=bar",
                "abc#frag",
                "abc&foo=bar",
                "abc%2fdef",
                "abc%252e",
                "abc:download",
                ".. ",
                "a\rb"
            };

            foreach (string invalid in invalidNames)
            {
                Assert.ThrowsException<ArgumentException>(
                    () => Transformers.TFileName(invalid),
                    $"Expected rejection for file name: {invalid}");
            }
        }

        [TestMethod]
        public void TLiveSpeechConfig_MultiSpeakerVoiceConfig_ReturnsSpeechConfig()
        {
            var speechConfig = new SpeechConfig
            {
                MultiSpeakerVoiceConfig = new MultiSpeakerVoiceConfig
                {
                    SpeakerVoiceConfigs = new List<SpeakerVoiceConfig>
                    {
                        new SpeakerVoiceConfig
                        {
                            Speaker = "Alice",
                            VoiceConfig = new VoiceConfig
                            {
                                PrebuiltVoiceConfig = new PrebuiltVoiceConfig { VoiceName = "kore" }
                            }
                        },
                        new SpeakerVoiceConfig
                        {
                            Speaker = "Bob",
                            VoiceConfig = new VoiceConfig
                            {
                                PrebuiltVoiceConfig = new PrebuiltVoiceConfig { VoiceName = "puck" }
                            }
                        }
                    }
                }
            };

            var result = Transformers.TLiveSpeechConfig(speechConfig);
            Assert.IsNotNull(result);
            Assert.IsNotNull(result.MultiSpeakerVoiceConfig);
            Assert.AreEqual(2, result.MultiSpeakerVoiceConfig.SpeakerVoiceConfigs?.Count);
            Assert.AreEqual("Alice", result.MultiSpeakerVoiceConfig.SpeakerVoiceConfigs?[0].Speaker);
            Assert.AreEqual("puck", result.MultiSpeakerVoiceConfig.SpeakerVoiceConfigs?[1].VoiceConfig?.PrebuiltVoiceConfig?.VoiceName);

            var jsonNode = JsonNode.Parse(
                "{\"multiSpeakerVoiceConfig\":{\"speakerVoiceConfigs\":[{\"speaker\":\"Alice\",\"voiceConfig\":{\"prebuiltVoiceConfig\":{\"voiceName\":\"kore\"}}}]}}");
            var fromJson = Transformers.TLiveSpeechConfig(jsonNode!);
            Assert.IsNotNull(fromJson);
            Assert.AreEqual("Alice", fromJson.MultiSpeakerVoiceConfig?.SpeakerVoiceConfigs?[0].Speaker);
            Assert.AreEqual("kore", fromJson.MultiSpeakerVoiceConfig?.SpeakerVoiceConfigs?[0].VoiceConfig?.PrebuiltVoiceConfig?.VoiceName);
        }
    }
}
