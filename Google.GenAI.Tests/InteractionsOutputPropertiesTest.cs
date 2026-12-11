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
/// Tests for the SDK-populated Interaction.OutputText / OutputImage / OutputAudio /
/// OutputVideo convenience fields.
/// </summary>
[TestClass]
public class InteractionsOutputPropertiesTest
{
    private const string UserInput = "{\"type\":\"user_input\",\"content\":[{\"type\":\"text\",\"text\":\"question\"}]}";
    private const string Thought = "{\"type\":\"thought\",\"signature\":\"sig\"}";
    private const string FunctionCall = "{\"type\":\"function_call\",\"id\":\"call-1\",\"name\":\"get_weather\",\"arguments\":{}}";
    private const string TrailingFunctionCall = "{\"type\":\"function_call\",\"id\":\"call_trailing\",\"name\":\"noop\",\"arguments\":{}}";
    private const string FunctionResult = "{\"type\":\"function_result\",\"call_id\":\"call-1\",\"result\":\"sunny\"}";
    private const string EmptyModelOutput = "{\"type\":\"model_output\"}";

    private static string ThoughtWithSignature(string signature) =>
        $"{{\"type\":\"thought\",\"signature\":{JsonSerializer.Serialize(signature, ModelsJsonContext.Default.String)},\"summary\":[{{\"type\":\"text\",\"text\":{JsonSerializer.Serialize("summary " + signature, ModelsJsonContext.Default.String)}}}]}}";

    private static string Text(string text) => $"{{\"type\":\"text\",\"text\":{JsonSerializer.Serialize(text, ModelsJsonContext.Default.String)}}}";
    private static string Image(string data) => $"{{\"type\":\"image\",\"data\":\"{data}\",\"mime_type\":\"image/png\"}}";
    private static string Audio(string data) => $"{{\"type\":\"audio\",\"data\":\"{data}\",\"mime_type\":\"audio/wav\"}}";
    private static string Video(string uri) => $"{{\"type\":\"video\",\"uri\":\"{uri}\",\"mime_type\":\"video/mp4\"}}";
    private static string ModelOutput(params string[] content) =>
        $"{{\"type\":\"model_output\",\"content\":[{string.Join(",", content)}]}}";

    private static string InteractionJson(params string[] steps) =>
        $"{{\"id\":\"interaction-1\",\"status\":\"completed\",\"steps\":[{string.Join(",", steps)}]}}";

    private static Interaction Deserialize(string json) =>
        JsonSerialization.Deserialize<Interaction>(json)!;

    private static Interaction Parse(params string[] steps) => Deserialize(InteractionJson(steps));

    [TestMethod]
    public void OutputText_LongDecodeMultiStep()
    {
        var interaction = Parse(
            ThoughtWithSignature("a"),
            ModelOutput(Text("First part. ")),
            ThoughtWithSignature("b"),
            ModelOutput(Text("Second part. ")),
            EmptyModelOutput,
            ModelOutput(Text("Third part.")),
            ThoughtWithSignature("c"));
        Assert.AreEqual("First part. Second part. Third part.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_ToolBoundary()
    {
        var interaction = Parse(
            ModelOutput(Text("Before tool call. ")),
            FunctionCall,
            FunctionResult,
            ThoughtWithSignature("a"),
            ModelOutput(Text("Final part 1. ")),
            ThoughtWithSignature("b"),
            ModelOutput(Text("Final part 2.")),
            TrailingFunctionCall);
        Assert.AreEqual("Final part 1. Final part 2.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_UserInputBoundary()
    {
        var interaction = Parse(
            ModelOutput(Text("Previous turn. ")),
            UserInput,
            ThoughtWithSignature("a"),
            ModelOutput(Text("A")),
            ThoughtWithSignature("b"),
            ModelOutput(Text("B")));
        Assert.AreEqual("AB", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_NonTextBarrier()
    {
        var interaction = Parse(
            ModelOutput(Text("X"), Image("aW1hZ2U=")),
            ThoughtWithSignature("a"),
            ModelOutput(Text("Y")));
        Assert.AreEqual("Y", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_SingleModelOutput()
    {
        var interaction = Parse(UserInput, ModelOutput(Text("Hello")));
        Assert.AreEqual("Hello", interaction.OutputText);
        Assert.IsNull(interaction.OutputImage);
        Assert.IsNull(interaction.OutputAudio);
        Assert.IsNull(interaction.OutputVideo);
    }

    [TestMethod]
    public void OutputText_ConcatenatesMultipleTextParts()
    {
        var interaction = Parse(UserInput, ModelOutput(Text("Hello, "), Text("world"), Text("!")));
        Assert.AreEqual("Hello, world!", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_SkipsThoughtsBetweenModelOutputs()
    {
        var interaction = Parse(
            UserInput, Thought, ModelOutput(Text("First. ")), Thought, ModelOutput(Text("Second.")));
        Assert.AreEqual("First. Second.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_StopsAtToolStepBoundary()
    {
        var interaction = Parse(
            UserInput,
            ModelOutput(Text("Let me check.")),
            FunctionCall,
            FunctionResult,
            ModelOutput(Text("It is sunny.")));
        Assert.AreEqual("It is sunny.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_SkipsTrailingToolStepsBeforeText()
    {
        var interaction = Parse(UserInput, ModelOutput(Text("Calling a tool.")), FunctionCall);
        Assert.AreEqual("Calling a tool.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_StopsAtUserInputBoundary()
    {
        var interaction = Parse(
            ModelOutput(Text("Previous turn. ")), UserInput, ModelOutput(Text("Current turn.")));
        Assert.AreEqual("Current turn.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_DoesNotLookPastUserInput()
    {
        var interaction = Parse(ModelOutput(Text("Previous turn.")), UserInput);
        Assert.IsNull(interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_SkipsEmptyModelOutput()
    {
        var interaction = Parse(
            UserInput, ModelOutput(Text("Part one. ")), EmptyModelOutput, ModelOutput(Text("Part two.")), EmptyModelOutput);
        Assert.AreEqual("Part one. Part two.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_NonTextContentStopsCollection()
    {
        var interaction = Parse(
            UserInput, ModelOutput(Text("Before image. "), Image("aW1n"), Text("After "), Text("image.")));
        Assert.AreEqual("After image.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_NonTextContentInEarlierStepStopsCollection()
    {
        var interaction = Parse(
            UserInput, ModelOutput(Text("Earlier. "), Image("aW1n")), ModelOutput(Text("Later.")));
        Assert.AreEqual("Later.", interaction.OutputText);
    }

    [TestMethod]
    public void OutputText_TrailingNonTextContentIsSkipped()
    {
        var interaction = Parse(UserInput, ModelOutput(Text("Caption"), Image("aW1n")));
        Assert.AreEqual("Caption", interaction.OutputText);
    }

    [TestMethod]
    public void OutputFields_LeftUnsetWhenNoOutput()
    {
        var interaction = Parse(UserInput, Thought, FunctionCall);
        Assert.IsNull(interaction.OutputText);
        Assert.IsNull(interaction.OutputImage);
        Assert.IsNull(interaction.OutputAudio);
        Assert.IsNull(interaction.OutputVideo);
    }

    [TestMethod]
    public void OutputFields_LeftUnsetWhenNoSteps()
    {
        var interaction = Deserialize("{\"id\":\"interaction-1\",\"status\":\"in_progress\"}");
        Assert.IsNull(interaction.OutputText);
        Assert.IsNull(interaction.OutputImage);
        Assert.IsNull(interaction.OutputAudio);
        Assert.IsNull(interaction.OutputVideo);
    }

    [TestMethod]
    public void OutputMedia_SelectsLastOfEachKindInCurrentTurn()
    {
        var interaction = Parse(
            ModelOutput(Image("b2xk"), Audio("b2xk"), Video("gs://old")),
            UserInput,
            ModelOutput(Image("Zmlyc3Q="), Audio("YXVkaW8="), Video("gs://first")),
            FunctionCall,
            ModelOutput(Image("c2Vjb25k"), Text("done")),
            ModelOutput(Video("gs://second")));
        Assert.IsNotNull(interaction.OutputImage);
        Assert.AreEqual("c2Vjb25k", interaction.OutputImage!.Data);
        Assert.IsNotNull(interaction.OutputAudio);
        Assert.AreEqual("YXVkaW8=", interaction.OutputAudio!.Data);
        Assert.IsNotNull(interaction.OutputVideo);
        Assert.AreEqual("gs://second", interaction.OutputVideo!.Uri);
        Assert.AreEqual("done", interaction.OutputText);
    }

    [TestMethod]
    public void OutputMedia_DoesNotLookPastUserInput()
    {
        var interaction = Parse(ModelOutput(Image("b2xk")), UserInput, ModelOutput(Text("text only")));
        Assert.IsNull(interaction.OutputImage);
        Assert.AreEqual("text only", interaction.OutputText);
    }

    [TestMethod]
    public void Populate_WorksOnManuallyConstructedInteraction()
    {
        var interaction = new Interaction
        {
            Status = InteractionStatus.Completed,
            Steps = new List<Step>
            {
                Step.CreateModelOutput(new ModelOutputStep
                {
                    Content = new List<Content>
                    {
                        Content.CreateText(new TextContent { Text = "a" }),
                        Content.CreateText(new TextContent { Text = "b" }),
                    },
                }),
            },
        };
        Assert.AreEqual("ab", interaction.OutputText);

        interaction.Steps!.Add(
            Step.CreateModelOutput(new ModelOutputStep
            {
                Content = new List<Content>
                {
                    Content.CreateText(new TextContent { Text = "c" }),
                },
            }));
        InteractionOutputs.Populate(interaction);
        Assert.AreEqual("abc", interaction.OutputText);
    }

    private class FakeHttpMessageHandler : HttpMessageHandler
    {
        public string ResponseBody { get; set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json"),
            });
        }
    }

    private static Client CreateClient(FakeHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var options = new ClientOptions { HttpClientFactory = () => httpClient };
        return new Client(vertexAI: false, apiKey: "test-key", clientOptions: options);
    }

#pragma warning disable CS0618 // Interactions API is experimental.
    [TestMethod]
    public async Task CreateGetCancel_PopulateOutputText()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = InteractionJson(
                UserInput, Thought, ModelOutput(Text("Hello ")), Thought, ModelOutput(Text("there"), Image("aW1n"))),
        };
        var client = CreateClient(handler);

        var createResponse = await client.Interactions.CreateAsync(
            CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
            {
                Model = "gemini-2.5-flash",
                Input = "hello",
            }));
        Assert.AreEqual("Hello there", createResponse.Interaction!.OutputText);
        Assert.AreEqual("aW1n", createResponse.Interaction!.OutputImage!.Data);

        var getResponse = await client.Interactions.GetAsync("interaction-1");
        Assert.AreEqual("Hello there", getResponse.Interaction!.OutputText);

        var cancelResponse = await client.Interactions.CancelAsync("interaction-1");
        Assert.AreEqual("Hello there", cancelResponse.Interaction!.OutputText);
    }
#pragma warning restore CS0618
}
