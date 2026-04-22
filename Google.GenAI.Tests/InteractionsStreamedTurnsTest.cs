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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils.Retries;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Model = Google.GenAI.Interactions.Models.Interactions.Model;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests
{
  [TestClass]
  public class InteractionsStreamedTurnsTest
  {
    [DataTestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task FreshStreamedTurnUsesFinalInteractionIdAndKeepsItsOwnInput(bool seeded, bool withTimeout)
    {
      string? seed = seeded ? Token("caller") : null;
      using var server = new StreamServer(
          Sse(Created("turn1-hop1"), Text("First "), Completed("turn1-hop1", "requires_continuation", Token("first"))),
          Sse(Created("turn1-final"), Text("answer."), Completed("turn1-final", "completed")),
          Sse(Created("turn2-hop1"), Text("Second "), Completed("turn2-hop1", "requires_continuation", Token("second"))),
          Sse(Created("turn2-final"), Text("answer."), Completed("turn2-final", "completed")));
      using var client = InteractionsContinuationTestSupport.MakeClient(server);

      var firstBody = Body(seeded ? null : "first question",
          previousId: seeded ? "caller-owner" : null, token: seed);
      var first = await client.Interactions.CreateAsync(
          firstBody, options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Timeout(withTimeout) });
      var firstStream = first.InteractionSSEStreamEvent!;
      var firstEvents = await Collect(firstStream);
      InteractionSseEventInteraction firstCompleted = LastInteraction(firstEvents);

      Assert.AreEqual("First answer.", OutputText(firstEvents));
      Assert.AreEqual("turn1-final", firstCompleted.Id);
      Assert.AreEqual("completed", firstCompleted.Status.Value);
      Assert.AreEqual(2, server.Bodies.Count);
      await AssertConsumed(firstStream, server, 2);

      var secondBody = Body("follow-up question", previousId: firstCompleted.Id);
      var second = await client.Interactions.CreateAsync(
          secondBody, options: new CreateInteractionOptions
          {
            RetryConfig = NoRetries,
            Timeout = Timeout(withTimeout),
          });
      var secondStream = second.InteractionSSEStreamEvent!;
      Assert.AreNotSame(firstStream, secondStream);
      var secondEvents = await Collect(secondStream);

      Assert.AreEqual("Second answer.", OutputText(secondEvents));
      Assert.AreEqual("turn2-final", LastInteraction(secondEvents).Id);
      Assert.AreEqual("completed", LastInteraction(secondEvents).Status.Value);
      Assert.AreEqual(4, server.Bodies.Count);
      await AssertConsumed(firstStream, server, 4);
      await AssertConsumed(secondStream, server, 4);

      AssertRequest(server.Bodies[0], ExpectedBody(seeded ? null : "first question",
          previousId: seeded ? "caller-owner" : null, token: seed));
      AssertRequest(server.Bodies[1], ExpectedBody(null, previousId: "turn1-hop1", token: Token("first")));
      AssertRequest(server.Bodies[2], ExpectedBody("follow-up question", previousId: "turn1-final"));
      AssertRequest(server.Bodies[3], ExpectedBody(null, previousId: "turn2-hop1", token: Token("second")));
      Assert.AreEqual(seed, firstBody.CreateModelInteraction!.ContinuationToken);
      Assert.AreEqual(seeded ? null : "first question", firstBody.CreateModelInteraction.Input?.Str);
      Assert.AreEqual(seeded ? "caller-owner" : null, firstBody.CreateModelInteraction.PreviousInteractionId);
      Assert.AreEqual("turn1-final", secondBody.CreateModelInteraction!.PreviousInteractionId);
      Assert.AreEqual("follow-up question", secondBody.CreateModelInteraction.Input!.Str);
      Assert.IsNull(secondBody.CreateModelInteraction.ContinuationToken);
    }

    [DataTestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task StreamedFunctionCallResumesWithCapturedToolResultInAFreshStream(bool seeded, bool withTimeout)
    {
      string? seed = seeded ? Token("caller") : null;
      using var server = new StreamServer(
          Sse(Created("tool-turn"),
              """{"event_type":"step.start","index":0,"step":{"type":"function_call","id":"call-7","name":"lookup_item","arguments":{}}}""",
              """{"event_type":"step.delta","index":0,"delta":{"type":"arguments_delta","arguments":"{\"item\":\"sample\","}}""",
              """{"event_type":"step.delta","index":0,"delta":{"type":"arguments_delta","arguments":"\"count\":2}"}}""",
              Completed("tool-turn", "requires_action", Token("action"))),
          Sse(Created("result-hop"), Text("Result "), Completed("result-hop", "requires_continuation", Token("result"))),
          Sse(Created("result-final"), Text("accepted."), Completed("result-final", "completed")));
      using var client = InteractionsContinuationTestSupport.MakeClient(server);
      var firstBody = Body(seeded ? null : "look up an item",
          previousId: seeded ? "caller-owner" : null, token: seed);
      firstBody.CreateModelInteraction!.Tools = new List<Tool> { Tool.CreateFunction(new Function { Name = "lookup_item" }) };

      var first = await client.Interactions.CreateAsync(
          firstBody, options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Timeout(withTimeout) });
      var firstStream = first.InteractionSSEStreamEvent!;
      var firstEvents = await Collect(firstStream);
      InteractionSseEventInteraction action = LastInteraction(firstEvents);
      FunctionCallStep call = firstEvents.Single(item => item.StepStart != null).StepStart!.GetStepFunctionCall()!;
      string argumentText = string.Concat(firstEvents.Select(item => item.StepDelta?.GetDeltaArgumentsDelta()?.Arguments));
      JsonNode arguments = JsonNode.Parse(argumentText)!;

      Assert.AreEqual("tool-turn", action.Id);
      Assert.AreEqual("requires_action", action.Status.Value);
      Assert.AreEqual("lookup_item", call.Name);
      Assert.AreEqual("call-7", call.Id);
      Assert.AreEqual("sample", arguments["item"]!.GetValue<string>());
      Assert.AreEqual(2, arguments["count"]!.GetValue<int>());
      Assert.AreEqual(1, server.Bodies.Count);
      await AssertConsumed(firstStream, server, 1);

      var result = new FunctionResultStep
      {
        Name = call.Name,
        CallId = call.Id,
        Result = FunctionResultStepResultUnion.CreateStr(
            arguments["item"]!.GetValue<string>() + ":" + arguments["count"]!.GetValue<int>()),
      };
      var secondBody = Body(InteractionsInput.CreateArrayOfStep(new List<Step> { Step.CreateFunctionResult(result) }), action.Id);
      var second = await client.Interactions.CreateAsync(
          secondBody, options: new CreateInteractionOptions
          {
            RetryConfig = NoRetries,
            Timeout = Timeout(withTimeout),
          });
      var secondStream = second.InteractionSSEStreamEvent!;
      Assert.AreNotSame(firstStream, secondStream);
      var secondEvents = await Collect(secondStream);

      Assert.AreEqual("Result accepted.", OutputText(secondEvents));
      Assert.AreEqual("result-final", LastInteraction(secondEvents).Id);
      Assert.AreEqual("completed", LastInteraction(secondEvents).Status.Value);
      Assert.AreEqual(3, server.Bodies.Count);
      await AssertConsumed(firstStream, server, 3);
      await AssertConsumed(secondStream, server, 3);

      var expectedFirst = ExpectedBody(seeded ? null : "look up an item",
          previousId: seeded ? "caller-owner" : null, token: seed);
      expectedFirst["tools"] = new JsonArray(new JsonObject { ["type"] = "function", ["name"] = "lookup_item" });
      AssertRequest(server.Bodies[0], expectedFirst);
      AssertRequest(server.Bodies[1], ExpectedBody(new JsonArray(new JsonObject
      {
        ["type"] = "function_result", ["name"] = "lookup_item", ["call_id"] = "call-7", ["result"] = "sample:2",
      }), previousId: "tool-turn"));
      AssertRequest(server.Bodies[2], ExpectedBody(null, previousId: "result-hop", token: Token("result")));
      Assert.AreEqual(seed, firstBody.CreateModelInteraction.ContinuationToken);
      Assert.AreEqual(seeded ? null : "look up an item", firstBody.CreateModelInteraction.Input?.Str);
      Assert.AreEqual(seeded ? "caller-owner" : null, firstBody.CreateModelInteraction.PreviousInteractionId);
      Assert.AreEqual("tool-turn", secondBody.CreateModelInteraction!.PreviousInteractionId);
      Assert.IsNull(secondBody.CreateModelInteraction.ContinuationToken);
      Assert.AreSame(result, secondBody.CreateModelInteraction.Input!.ArrayOfStep![0].FunctionResultStep);
      Assert.AreEqual("sample:2", result.Result.Str);
    }

    private static readonly RetryConfig NoRetries = InteractionsContinuationTestSupport.NoRetries;

    private static string Token(string value) => InteractionsContinuationTestSupport.EncodeToken(value);

    private static TimeSpan? Timeout(bool enabled) => enabled ? TimeSpan.FromSeconds(30) : null;

    private static CreateInteractionRequestBody Body(InteractionsInput? input, string? previousId = null, string? token = null) =>
        CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
        {
          Model = Model.Of("sample-model"), Input = input, PreviousInteractionId = previousId,
          ContinuationToken = token, Store = true, Stream = true,
        });

    private static JsonObject ExpectedBody(JsonNode? input, string? previousId = null, string? token = null)
    {
      var body = new JsonObject { ["model"] = "sample-model", ["store"] = true, ["stream"] = true };
      if (input != null) body["input"] = input;
      if (previousId != null) body["previous_interaction_id"] = previousId;
      if (token != null) body["continuation_token"] = token;
      return body;
    }

    private static void AssertRequest(JsonObject actual, JsonObject expected) =>
        Assert.IsTrue(JsonNode.DeepEquals(expected, actual), $"Expected {expected}; got {actual}.");

    private static async Task<List<InteractionSSEEvent>> Collect(IAsyncEnumerable<InteractionSSEStreamEvent> stream)
    {
      var events = new List<InteractionSSEEvent>();
      await foreach (var item in stream) events.Add(item.Data!);
      return events;
    }

    private static InteractionSseEventInteraction LastInteraction(List<InteractionSSEEvent> events) =>
        events.Last(item => item.InteractionCompletedEvent != null).InteractionCompletedEvent!.Interaction;

    private static string OutputText(List<InteractionSSEEvent> events) =>
        string.Concat(events.Select(item => item.StepDelta?.GetDeltaText()?.Text));

    private static async Task AssertConsumed(IAsyncEnumerable<InteractionSSEStreamEvent> stream, StreamServer server, int sends)
    {
      Assert.AreEqual(0, (await Collect(stream)).Count);
      Assert.AreEqual(sends, server.Bodies.Count);
    }

    private static string Sse(params string[] events) => string.Join("\n\n", events.Select(item => "data: " + item)) + "\n\ndata: [DONE]\n\n";

    private static string Created(string id) => new JsonObject
    {
      ["event_type"] = "interaction.created",
      ["interaction"] = new JsonObject { ["id"] = id, ["status"] = "in_progress" },
    }.ToJsonString();

    private static string Text(string text) => new JsonObject
    {
      ["event_type"] = "step.delta", ["index"] = 0,
      ["delta"] = new JsonObject { ["type"] = "text", ["text"] = text },
    }.ToJsonString();

    private static string Completed(string id, string status, string? token = null)
    {
      var interaction = new JsonObject { ["id"] = id, ["status"] = status };
      if (token != null) interaction["continuation_token"] = token;
      return new JsonObject { ["event_type"] = "interaction.completed", ["interaction"] = interaction }.ToJsonString();
    }

    private sealed class StreamServer(params string[] hops) : HttpMessageHandler
    {
      public List<JsonObject> Bodies { get; } = new();

      protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
      {
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Bodies.Add(JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject());
        if (Bodies.Count > hops.Length) throw new InvalidOperationException("Unexpected streamed request.");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(hops[Bodies.Count - 1], Encoding.UTF8, "text/event-stream"),
        };
      }
    }
  }
}
