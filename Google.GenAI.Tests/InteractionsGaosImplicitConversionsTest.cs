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
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Credentials;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsGaosImplicitConversionsTest
{
    [TestMethod]
    public void CreateInteractionRequestBody_ImplicitConversions()
    {
        var modelInteraction = new CreateModelInteraction();
        CreateInteractionRequestBody bodyFromModel = modelInteraction;
        Assert.IsNotNull(bodyFromModel.CreateModelInteraction);
        Assert.AreSame(modelInteraction, bodyFromModel.CreateModelInteraction);
        Assert.AreEqual(CreateInteractionRequestBodyType.CreateModelInteraction, bodyFromModel.Type);

        var agentInteraction = new CreateAgentInteraction();
        CreateInteractionRequestBody bodyFromAgent = agentInteraction;
        Assert.IsNotNull(bodyFromAgent.CreateAgentInteraction);
        Assert.AreSame(agentInteraction, bodyFromAgent.CreateAgentInteraction);
        Assert.AreEqual(CreateInteractionRequestBodyType.CreateAgentInteraction, bodyFromAgent.Type);
    }

    [TestMethod]
    public void InteractionsInput_ImplicitConversions()
    {
        InteractionsInput inputFromString = "What is 1+1?";
        Assert.AreEqual("What is 1+1?", inputFromString.Str);
        Assert.AreEqual(InteractionsInputType.Str, inputFromString.Type);

        var content = Content.CreateText(new TextContent { Text = "hello" });
        InteractionsInput inputFromContent = content;
        Assert.AreSame(content, inputFromContent.Content);
        Assert.AreEqual(InteractionsInputType.Content, inputFromContent.Type);

        var contentList = new List<Content> { content };
        InteractionsInput inputFromContentList = contentList;
        Assert.AreSame(contentList, inputFromContentList.ArrayOfContent);
        Assert.AreEqual(InteractionsInputType.ArrayOfContent, inputFromContentList.Type);

        var stepList = new List<Step>();
        InteractionsInput inputFromStepList = stepList;
        Assert.AreSame(stepList, inputFromStepList.ArrayOfStep);
        Assert.AreEqual(InteractionsInputType.ArrayOfStep, inputFromStepList.Type);
    }

    [TestMethod]
    public void ResponseFormat_ImplicitConversions()
    {
        var dict = new Dictionary<string, object> { ["type"] = "json_object" };
        ResponseFormat rfFromDict = dict;
        Assert.AreSame(dict, rfFromDict.MapOfAny);
        Assert.AreEqual(ResponseFormatType.MapOfAny, rfFromDict.Type);

        var textRf = new TextResponseFormat();
        ResponseFormat rfFromText = textRf;
        Assert.AreSame(textRf, rfFromText.TextResponseFormat);
        Assert.AreEqual(ResponseFormatType.TextResponseFormat, rfFromText.Type);
    }

    [TestMethod]
    public void CreateModelInteractionResponseFormat_ImplicitConversions()
    {
        var dict = new Dictionary<string, object> { ["type"] = "json_object" };
        CreateModelInteractionResponseFormat rfFromDict = dict;
        Assert.IsNotNull(rfFromDict.ResponseFormat?.MapOfAny);
        Assert.AreSame(dict, rfFromDict.ResponseFormat.MapOfAny);
        Assert.AreEqual(CreateModelInteractionResponseFormatType.ResponseFormat, rfFromDict.Type);

        ResponseFormat rf = dict;
        CreateModelInteractionResponseFormat rfFromRf = rf;
        Assert.AreSame(rf, rfFromRf.ResponseFormat);
        Assert.AreEqual(CreateModelInteractionResponseFormatType.ResponseFormat, rfFromRf.Type);

        var rfList = new List<ResponseFormat> { rf };
        CreateModelInteractionResponseFormat rfFromList = rfList;
        Assert.AreSame(rfList, rfFromList.ArrayOfResponseFormat);
        Assert.AreEqual(CreateModelInteractionResponseFormatType.ArrayOfResponseFormat, rfFromList.Type);
    }

    [TestMethod]
    public void CreateAgentInteractionResponseFormat_ImplicitConversions()
    {
        var dict = new Dictionary<string, object> { ["type"] = "json_object" };
        CreateAgentInteractionResponseFormat rfFromDict = dict;
        Assert.IsNotNull(rfFromDict.ResponseFormat?.MapOfAny);
        Assert.AreSame(dict, rfFromDict.ResponseFormat.MapOfAny);
        Assert.AreEqual(CreateAgentInteractionResponseFormatType.ResponseFormat, rfFromDict.Type);

        ResponseFormat rf = dict;
        CreateAgentInteractionResponseFormat rfFromRf = rf;
        Assert.AreSame(rf, rfFromRf.ResponseFormat);
        Assert.AreEqual(CreateAgentInteractionResponseFormatType.ResponseFormat, rfFromRf.Type);
    }

    [TestMethod]
    public void Content_ImplicitConversions()
    {
        Content contentFromString = "hello world";
        Assert.IsNotNull(contentFromString.TextContent);
        Assert.AreEqual("hello world", contentFromString.TextContent.Text);
        Assert.AreEqual(ContentType.Text, contentFromString.Type);

        var textContent = new TextContent { Text = "test" };
        Content contentFromText = textContent;
        Assert.AreSame(textContent, contentFromText.TextContent);
        Assert.AreEqual(ContentType.Text, contentFromText.Type);

        var imgContent = new ImageContent();
        Content contentFromImage = imgContent;
        Assert.AreSame(imgContent, contentFromImage.ImageContent);
        Assert.AreEqual(ContentType.Image, contentFromImage.Type);
    }

    [TestMethod]
    public void InteractionsInput_NestedContentMemberConversions()
    {
        var text = new TextContent { Text = "hello" };
        InteractionsInput inputFromText = text;
        Assert.AreEqual(InteractionsInputType.Content, inputFromText.Type);
        Assert.IsNotNull(inputFromText.Content);
        Assert.AreEqual(ContentType.Text, inputFromText.Content.Type);
        Assert.AreSame(text, inputFromText.Content.TextContent);

        var image = new ImageContent();
        InteractionsInput inputFromImage = image;
        Assert.AreEqual(InteractionsInputType.Content, inputFromImage.Type);
        Assert.IsNotNull(inputFromImage.Content);
        Assert.AreEqual(ContentType.Image, inputFromImage.Content.Type);
        Assert.AreSame(image, inputFromImage.Content.ImageContent);
    }

    [TestMethod]
    public void ResponseFormat_NestedMemberConversions()
    {
        var text = new TextResponseFormat();

        CreateModelInteractionResponseFormat modelFormat = text;
        Assert.AreEqual(CreateModelInteractionResponseFormatType.ResponseFormat, modelFormat.Type);
        Assert.IsNotNull(modelFormat.ResponseFormat);
        Assert.AreSame(text, modelFormat.ResponseFormat.TextResponseFormat);

        CreateAgentInteractionResponseFormat agentFormat = text;
        Assert.AreEqual(CreateAgentInteractionResponseFormatType.ResponseFormat, agentFormat.Type);
        Assert.IsNotNull(agentFormat.ResponseFormat);
        Assert.AreSame(text, agentFormat.ResponseFormat.TextResponseFormat);
    }

    [TestMethod]
    public void NullConvertsToNull()
    {
        TextContent? text = null;
        string? str = null;

        Content? contentFromText = text;
        Content? contentFromString = str;
        Step? stepFromUser = (UserInputStep?)null;
        InteractionsInput? inputFromText = text;
        CreateModelInteractionResponseFormat? formatFromNull = (TextResponseFormat?)null;

        Assert.IsNull(contentFromText);
        Assert.IsNull(contentFromString);
        Assert.IsNull(stepFromUser);
        Assert.IsNull(inputFromText);
        Assert.IsNull(formatFromNull);
    }

    [TestMethod]
    public void EndToEnd_ContentInputAndTypedResponseFormat()
    {
        CreateInteractionRequestBody body = new CreateModelInteraction
        {
            Input = new TextContent { Text = "What is 1+1?" },
            ResponseFormat = new TextResponseFormat(),
        };

        Assert.IsNotNull(body.CreateModelInteraction);
        Assert.AreEqual(InteractionsInputType.Content, body.CreateModelInteraction.Input?.Type);
        Assert.AreEqual("What is 1+1?", body.CreateModelInteraction.Input?.Content?.TextContent?.Text);
        Assert.IsNotNull(body.CreateModelInteraction.ResponseFormat?.ResponseFormat?.TextResponseFormat);
    }

    [TestMethod]
    public void EndToEnd_ErgonomicInteractionCreation()
    {
        // Tests the exact scenario from Matthew Tang's feedback doc:
        CreateInteractionRequestBody body = new CreateModelInteraction
        {
            Input = "What is 1+1?",
            ResponseFormat = new Dictionary<string, object>
            {
                ["type"] = "json_object"
            }
        };

        Assert.IsNotNull(body.CreateModelInteraction);
        Assert.AreEqual(CreateInteractionRequestBodyType.CreateModelInteraction, body.Type);
        Assert.IsNotNull(body.CreateModelInteraction.Input);
        Assert.AreEqual("What is 1+1?", body.CreateModelInteraction.Input.Str);
        Assert.IsNotNull(body.CreateModelInteraction.ResponseFormat?.ResponseFormat?.MapOfAny);
        Assert.AreEqual("json_object", body.CreateModelInteraction.ResponseFormat.ResponseFormat.MapOfAny["type"]);
    }

    [TestMethod]
    public void Tool_And_CredentialCreateParams_ImplicitConversions()
    {
        var function = new Function { Name = "get_weather", Description = "Fetches weather" };
        Interactions.Models.Interactions.Tool toolFromFunction = function;
        Assert.AreEqual(ToolType.Function, toolFromFunction.Type);
        Assert.AreSame(function, toolFromFunction.Function);

        var search = new Interactions.Models.Interactions.GoogleSearch();
        Interactions.Models.Interactions.Tool toolFromSearch = search;
        Assert.AreEqual(ToolType.GoogleSearch, toolFromSearch.Type);
        Assert.AreSame(search, toolFromSearch.GoogleSearch);

        var bearer = new HttpBearerConfig { Id = "cred_1", Token = "secret" };
        CredentialCreateParams credFromBearer = bearer;
        Assert.AreEqual(CredentialCreateParamsType.BearerToken, credFromBearer.Type);
        Assert.AreSame(bearer, credFromBearer.HttpBearerConfig);
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Handler { get; set; } = default!;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Handler(request);
    }

    [TestMethod]
    public async Task CreateAsync_SerializesImplicitlyConvertedStepHistoryAndToolsOverWire()
    {
        var handler = new FakeHttpMessageHandler();
        var httpClient = new HttpClient(handler);
        var client = new Client(
            vertexAI: false,
            apiKey: "test-api-key",
            clientOptions: new Types.ClientOptions { HttpClientFactory = () => httpClient });

        string? capturedBodyJson = null;
        handler.Handler = async req =>
        {
            capturedBodyJson = req.Content != null ? await req.Content.ReadAsStringAsync() : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"id\":\"inter_wire_1\",\"status\":\"completed\"}",
                    Encoding.UTF8,
                    "application/json"),
            };
        };

        CreateInteractionRequestBody body = new CreateModelInteraction
        {
            Model = "gemini-2.5-flash",
            Input = new List<Step>
            {
                new UserInputStep { Content = new List<Interactions.Models.Interactions.Content> { "What is 2+2?" } },
                new ModelOutputStep { Content = new List<Interactions.Models.Interactions.Content> { "4." } },
                new UserInputStep { Content = new List<Interactions.Models.Interactions.Content> { "Multiply that by 3." } },
            },
            Tools = new List<Interactions.Models.Interactions.Tool>
            {
                new Interactions.Models.Interactions.GoogleSearch(),
                new Function { Name = "calc", Description = "Calculator" },
            },
            ResponseFormat = new TextResponseFormat(),
        };

        var response = await client.Interactions.CreateAsync(
            body, options: new CreateInteractionOptions { AutomaticContinuation = false });
        Assert.AreEqual("inter_wire_1", response.Interaction?.Id);
        Assert.IsNotNull(capturedBodyJson);

        var parsed = JsonNode.Parse(capturedBodyJson)!;
        Assert.AreEqual("gemini-2.5-flash", parsed["model"]?.GetValue<string>());

        var inputSteps = parsed["input"] as JsonArray;
        Assert.IsNotNull(inputSteps);
        Assert.AreEqual(3, inputSteps.Count);
        Assert.AreEqual("user_input", inputSteps[0]?["type"]?.GetValue<string>());
        Assert.AreEqual("text", inputSteps[0]?["content"]?[0]?["type"]?.GetValue<string>());
        Assert.AreEqual("What is 2+2?", inputSteps[0]?["content"]?[0]?["text"]?.GetValue<string>());
        Assert.AreEqual("model_output", inputSteps[1]?["type"]?.GetValue<string>());
        Assert.AreEqual("4.", inputSteps[1]?["content"]?[0]?["text"]?.GetValue<string>());
        Assert.AreEqual("user_input", inputSteps[2]?["type"]?.GetValue<string>());
        Assert.AreEqual("Multiply that by 3.", inputSteps[2]?["content"]?[0]?["text"]?.GetValue<string>());

        var tools = parsed["tools"] as JsonArray;
        Assert.IsNotNull(tools);
        Assert.AreEqual(2, tools.Count);
        Assert.AreEqual("google_search", tools[0]?["type"]?.GetValue<string>());
        Assert.AreEqual("function", tools[1]?["type"]?.GetValue<string>());
        Assert.AreEqual("calc", tools[1]?["name"]?.GetValue<string>());

        Assert.AreEqual("text", parsed["response_format"]?["type"]?.GetValue<string>());
    }
}
