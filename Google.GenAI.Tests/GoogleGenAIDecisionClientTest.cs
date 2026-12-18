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

#pragma warning disable MEAI001 // Experimental AI API

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions;
using Google.GenAI.Interactions.Models.Errors;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Native = Google.GenAI.Interactions.Models.Decisions;
using NativeEnvelope = Google.GenAI.Interactions.Models.Requests.CreateDecisionResponse;
using NativeOptions = Google.GenAI.Interactions.Models.Requests.CreateDecisionOptions;
using NativeRequest = Google.GenAI.Interactions.Models.Requests.CreateDecisionRequest;

namespace Google.GenAI.Tests;

[TestClass]
public class GoogleGenAIDecisionClientTest
{
  private const string EmptyResponseJson = """{"answers":{}}""";

  [TestMethod]
  public void AsIDecisionClient_NullArguments_Throw()
  {
    Assert.ThrowsException<ArgumentNullException>(() => ((Client)null!).AsIDecisionClient());
    Assert.ThrowsException<ArgumentNullException>(() => ((IDecisions)null!).AsIDecisionClient());
  }

  [TestMethod]
  public void GetService_ReturnsMetadataAndUnderlyingClients()
  {
    using var client = new Client(apiKey: "test-key");
    using IDecisionClient decisionClient = client.AsIDecisionClient("gemini-decision-2");

    var metadata = decisionClient.GetService<DecisionClientMetadata>();
    Assert.IsNotNull(metadata);
    Assert.AreEqual("gcp.gen_ai", metadata.ProviderName);
    Assert.AreEqual("gemini-decision-2", metadata.DefaultModelId);
    CollectionAssert.AreEqual(
        new[] { DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score },
        metadata.SupportedKinds!.ToArray());
    Assert.AreSame(client, decisionClient.GetService<Client>());
    Assert.IsNotNull(decisionClient.GetService<IDecisions>());
    Assert.AreSame(decisionClient, decisionClient.GetService<IDecisionClient>());
    Assert.IsNull(decisionClient.GetService<DecisionClientMetadata>("key"));
    Assert.ThrowsException<ArgumentNullException>(() => decisionClient.GetService(null!));

    var decisions = new Mock<IDecisions>().Object;
    using IDecisionClient fromDecisions = decisions.AsIDecisionClient();
    Assert.AreSame(decisions, fromDecisions.GetService<IDecisions>());
    Assert.IsNull(fromDecisions.GetService<Client>());
  }

  [TestMethod]
  public async Task GetDecisionAsync_SerializesQuestionsTextInputAndDeserializesAnswers()
  {
    const string ResponseJson = """
      {
        "answers": {
          "positive": { "type": "noul", "noul": 0.91, "confidence": 0.82 },
          "topic": {
            "type": "choice",
            "choice": "film",
            "confidence": 0.7,
            "probabilities": { "food": 0.3, "film": 0.7 }
          },
          "quality": {
            "type": "score",
            "score": 1.6,
            "confidence": 0.6,
            "probabilities": { "0": 0.1, "1": 0.2, "2": 0.7 },
            "legend": { "0": "Poor", "1": "Fine", "2": "Great" }
          }
        },
        "usage": {
          "total_input_tokens": 12,
          "total_output_tokens": 0,
          "total_tokens": 12,
          "total_cached_tokens": 4,
          "total_thought_tokens": 1
        }
      }
      """;

    var transport = new InteractionsTestTransport((HttpStatusCode.OK, ResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    var request = new DecisionRequest(new DecisionQuestion[]
    {
      new BinaryDecisionQuestion("positive", "Is the review positive?", "The review is positive.", "The review is negative."),
      new ChoiceDecisionQuestion("topic", new[]
      {
        new DecisionCandidate("food", "About food"),
        new DecisionCandidate("film", new List<AIContent> { new TextContent("About "), new TextContent("film") }),
      }, "Pick the topic."),
      new ScoreDecisionQuestion("quality", new[]
      {
        new DecisionScoreLevel("bad", "Poor"),
        new DecisionScoreLevel("ok", "Fine"),
        new DecisionScoreLevel("good", "Great"),
      }, new List<AIContent> { new TextContent("Rate it."), new TextContent("Be strict.") }),
    })
    {
      Contents = new List<AIContent> { new TextContent("The movie was fantastic.") },
    };

    DecisionResponse response = await client.GetDecisionAsync(request);

    Assert.AreEqual(HttpMethod.Post, transport.Single.Method);
    Assert.AreEqual("https://example.test/v1beta/decisions", transport.Single.Uri);
    Assert.AreEqual("application/json", transport.Single.ContentType);
    JsonAssert.AreEqual(
        """
        {
          "model": "gemini-decision-2",
          "input": "The movie was fantastic.",
          "questions": {
            "positive": {
              "type": "noul",
              "instructions": "Is the review positive?",
              "criteria": {
                "true_description": "The review is positive.",
                "false_description": "The review is negative."
              }
            },
            "topic": {
              "type": "choice",
              "instructions": "Pick the topic.",
              "criteria": {
                "food": "About food",
                "film": "About film"
              }
            },
            "quality": {
              "type": "score",
              "instructions": [
                { "type": "text", "text": "Rate it." },
                { "type": "text", "text": "Be strict." }
              ],
              "criteria": ["Poor", "Fine", "Great"]
            }
          }
        }
        """,
        transport.Single.Body);

    Assert.AreEqual("gemini-decision-2", response.ModelId);
    Assert.IsInstanceOfType(response.RawRepresentation, typeof(Native.CreateDecisionResponse));
    Assert.AreEqual(12, response.Usage!.InputTokenCount);
    Assert.AreEqual(0, response.Usage.OutputTokenCount);
    Assert.AreEqual(12, response.Usage.TotalTokenCount);
    Assert.AreEqual(4, response.Usage.CachedInputTokenCount);
    Assert.AreEqual(1, response.Usage.ReasoningTokenCount);

    var binary = (BinaryDecisionAnswer)response.GetAnswer("positive");
    Assert.AreEqual(0.91, binary.TrueProbability);
    Assert.AreEqual(0.82, binary.AdditionalProperties!["confidence"]);
    Assert.IsInstanceOfType(binary.RawRepresentation, typeof(Native.Answer));

    var choice = (ChoiceDecisionAnswer)response.GetAnswer("topic");
    Assert.AreEqual("film", choice.SelectedCandidateId);
    Assert.AreEqual(0.7, choice.Probabilities.Single(p => p.Id == "film").Value);
    Assert.AreEqual(0.7, choice.AdditionalProperties!["confidence"]);

    var score = (ScoreDecisionAnswer)response.GetAnswer("quality");
    Assert.AreEqual(1.6, score.Score);
    // The service keys score probabilities by level position; callers see their own level IDs.
    CollectionAssert.AreEqual(new[] { "bad", "ok", "good" }, score.Probabilities.Select(p => p.Id).ToArray());
    CollectionAssert.AreEqual(new[] { 0.1, 0.2, 0.7 }, score.Probabilities.Select(p => p.Value).ToArray());
    Assert.AreEqual(0.6, score.AdditionalProperties!["confidence"]);
  }

  [TestMethod]
  public async Task GetDecisionAsync_QuestionWithoutInstructions_SerializesEmptyInstructions()
  {
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, EmptyResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    var request = new DecisionRequest(new DecisionQuestion[]
    {
      new BinaryDecisionQuestion("q", instructions: null, trueDescription: "yes", falseDescription: "no"),
    })
    {
      Contents = new List<AIContent> { new TextContent("input") },
    };
    await client.GetDecisionAsync(request);

    JsonAssert.AreEqual(
        """
        {
          "model": "gemini-decision-2",
          "input": "input",
          "questions": {
            "q": {
              "type": "noul",
              "instructions": "",
              "criteria": {
                "true_description": "yes",
                "false_description": "no"
              }
            }
          }
        }
        """,
        transport.Single.Body);
  }

  [TestMethod]
  public async Task GetDecisionAsync_SerializesMediaAndStateInputs()
  {
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, EmptyResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    var request = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Is it valid?") })
    {
      State = JsonDocument.Parse("""{"stage":"review"}""").RootElement,
      Contents = new List<AIContent>
      {
        new TextContent("text"),
        new DataContent(new byte[] { 1, 2, 3 }, "image/png"),
        new DataContent(new byte[] { 4 }, "audio/wav"),
        new DataContent(new byte[] { 5 }, "video/mp4"),
        new DataContent(new byte[] { 6 }, "application/pdf"),
        new UriContent(new Uri("https://example.com/cat.jpg"), "image/jpeg"),
      },
    };

    await client.GetDecisionAsync(request);

    string pngB64 = Convert.ToBase64String(new byte[] { 1, 2, 3 });
    string wavB64 = Convert.ToBase64String(new byte[] { 4 });
    string mp4B64 = Convert.ToBase64String(new byte[] { 5 });
    string pdfB64 = Convert.ToBase64String(new byte[] { 6 });
    JsonAssert.AreEqual(
        $$"""
        {
          "model": "gemini-decision-2",
          "input": [
            { "type": "text", "text": "{\"stage\":\"review\"}" },
            { "type": "text", "text": "text" },
            { "type": "image", "data": "{{pngB64}}", "mime_type": "image/png" },
            { "type": "audio", "data": "{{wavB64}}", "mime_type": "audio/wav" },
            { "type": "video", "data": "{{mp4B64}}", "mime_type": "video/mp4" },
            { "type": "document", "data": "{{pdfB64}}", "mime_type": "application/pdf" },
            { "type": "image", "uri": "https://example.com/cat.jpg", "mime_type": "image/jpeg" }
          ],
          "questions": {
            "q": {
              "type": "noul",
              "instructions": "Is it valid?"
            }
          }
        }
        """,
        transport.Single.Body);
  }

  [DataTestMethod]
  [DataRow("\"plain state\"", "\"plain state\"")]
  [DataRow("[1,2]", "\"[1,2]\"")]
  [DataRow("42", "\"42\"")]
  [DataRow("null", "\"null\"")]
  public async Task GetDecisionAsync_StateOnly_SerializesByJsonKind(string stateJson, string expectedInputJson)
  {
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, EmptyResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    var request = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })
    {
      State = JsonDocument.Parse(stateJson).RootElement,
    };
    await client.GetDecisionAsync(request);

    JsonAssert.AreEqual(
        $$"""
        {
          "model": "gemini-decision-2",
          "input": {{expectedInputJson}},
          "questions": {
            "q": { "type": "noul", "instructions": "Valid?" }
          }
        }
        """,
        transport.Single.Body);
  }

  [TestMethod]
  public async Task GetDecisionAsync_UnsupportedInputs_ThrowNotSupportedWithoutCallingTransport()
  {
    var transport = new InteractionsTestTransport();
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    var unsupportedContent = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })
    {
      Contents = new List<AIContent> { new FunctionCallContent("call", "fn") },
    };
    await Assert.ThrowsExceptionAsync<NotSupportedException>(() => client.GetDecisionAsync(unsupportedContent));

    var unsupportedMedia = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })
    {
      Contents = new List<AIContent> { new DataContent(new byte[] { 1 }, "application/octet-stream") },
    };
    await Assert.ThrowsExceptionAsync<NotSupportedException>(() => client.GetDecisionAsync(unsupportedMedia));

    var imageInstructions = new DecisionRequest(new DecisionQuestion[]
    {
      new BinaryDecisionQuestion("q", new List<AIContent> { new DataContent(new byte[] { 1 }, "image/png") }),
    })
    {
      Contents = new List<AIContent> { new TextContent("input") },
    };
    await Assert.ThrowsExceptionAsync<NotSupportedException>(() => client.GetDecisionAsync(imageInstructions));

    var imageCandidate = new DecisionRequest(new DecisionQuestion[]
    {
      new ChoiceDecisionQuestion("q", new[]
      {
        new DecisionCandidate("a", new List<AIContent> { new DataContent(new byte[] { 1 }, "image/png") }),
        new DecisionCandidate("b", "b"),
      }, "Pick."),
    })
    {
      Contents = new List<AIContent> { new TextContent("input") },
    };
    await Assert.ThrowsExceptionAsync<NotSupportedException>(() => client.GetDecisionAsync(imageCandidate));

    Assert.AreEqual(0, transport.Requests.Count);
  }

  [TestMethod]
  public async Task GetDecisionAsync_NoStateOrContents_ThrowsArgumentExceptionWithoutCallingTransport()
  {
    var transport = new InteractionsTestTransport();
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    await Assert.ThrowsExceptionAsync<ArgumentException>(() =>
        client.GetDecisionAsync(new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })));
    await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => client.GetDecisionAsync(null!));
    Assert.AreEqual(0, transport.Requests.Count);
  }

  [TestMethod]
  public async Task GetDecisionAsync_ModelAndRawRepresentationFactory_AreHonoredOverWire()
  {
    var transport = new InteractionsTestTransport(
        (HttpStatusCode.OK, EmptyResponseJson),
        (HttpStatusCode.OK, EmptyResponseJson),
        (HttpStatusCode.OK, EmptyResponseJson),
        (HttpStatusCode.OK, EmptyResponseJson),
        (HttpStatusCode.OK, EmptyResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("default-model");

    var request = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })
    {
      Contents = new List<AIContent> { new TextContent("input") },
    };

    await client.GetDecisionAsync(request, new DecisionOptions { ModelId = "override-model" });
    Assert.AreEqual("https://example.test/v1beta/decisions", transport.Requests[0].Uri);
    JsonAssert.AreEqual(
        """{"model":"override-model","input":"input","questions":{"q":{"type":"noul","instructions":"Valid?"}}}""",
        transport.Requests[0].Body);

    var seed = new Native.CreateDecisionRequest { Model = "seed-model", Input = "preamble" };
    await client.GetDecisionAsync(request, new DecisionOptions { ModelId = "ignored", RawRepresentationFactory = _ => seed });
    JsonAssert.AreEqual(
        """
        {
          "model": "seed-model",
          "input": [
            { "type": "text", "text": "preamble" },
            { "type": "text", "text": "input" }
          ],
          "questions": { "q": { "type": "noul", "instructions": "Valid?" } }
        }
        """,
        transport.Requests[1].Body);

    await client.GetDecisionAsync(request, new DecisionOptions
    {
      RawRepresentationFactory = _ => new NativeOptions { ApiVersion = "v1alpha", Timeout = TimeSpan.FromSeconds(5) },
    });
    Assert.AreEqual("https://example.test/v1alpha/decisions", transport.Requests[2].Uri);
    JsonAssert.AreEqual(
        """{"model":"default-model","input":"input","questions":{"q":{"type":"noul","instructions":"Valid?"}}}""",
        transport.Requests[2].Body);

    await client.GetDecisionAsync(request, new DecisionOptions
    {
      RawRepresentationFactory = _ => new NativeRequest { ApiVersion = "v1alpha", Body = new Native.CreateDecisionRequest { Model = "env-model" } },
    });
    Assert.AreEqual("https://example.test/v1alpha/decisions", transport.Requests[3].Uri);
    JsonAssert.AreEqual(
        """{"model":"env-model","input":"input","questions":{"q":{"type":"noul","instructions":"Valid?"}}}""",
        transport.Requests[3].Body);

    using IDecisionClient noDefaultClient = genaiClient.AsIDecisionClient();
    DecisionResponse noModelResponse = await noDefaultClient.GetDecisionAsync(request);
    JsonAssert.AreEqual(
        """{"model":"","input":"input","questions":{"q":{"type":"noul","instructions":"Valid?"}}}""",
        transport.Requests[4].Body);
    Assert.IsNull(noModelResponse.ModelId);
  }

  [TestMethod]
  public async Task GetDecisionAsync_MissingAndExtraAnswers_HandledPerAbstractionContract()
  {
    const string ResponseJson = """
      {
        "answers": {
          "positive": { "type": "noul", "noul": 0.5, "confidence": 0.5 },
          "unrequested": { "type": "noul", "noul": 0.9, "confidence": 0.9 }
        }
      }
      """;
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, ResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    DecisionResponse response = await client.GetDecisionAsync(CreateThreeKindRequest());

    Assert.AreEqual(3, response.Answers.Count);
    Assert.IsInstanceOfType(response.GetAnswer("positive"), typeof(BinaryDecisionAnswer));
    var unansweredChoice = (UnansweredDecisionAnswer)response.GetAnswer("topic");
    Assert.AreEqual(DecisionKind.Choice, unansweredChoice.Kind);
    Assert.IsNull(unansweredChoice.Reason);
    Assert.IsInstanceOfType(response.GetAnswer("quality"), typeof(UnansweredDecisionAnswer));
  }

  [TestMethod]
  public async Task GetDecisionAsync_BlockedPrompt_AllQuestionsRefused()
  {
    const string ResponseJson = """
      {
        "prompt_feedback": {
          "block_reason": "safety",
          "block_reason_message": "blocked by policy"
        }
      }
      """;
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, ResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    DecisionResponse response = await client.GetDecisionAsync(CreateThreeKindRequest());

    Assert.AreEqual(3, response.Answers.Count);
    foreach (DecisionAnswer answer in response.Answers)
    {
      var unanswered = (UnansweredDecisionAnswer)answer;
      Assert.AreEqual(DecisionUnansweredReason.Refusal, unanswered.Reason);
      Assert.AreEqual("safety", unanswered.AdditionalProperties!["block_reason"]);
      Assert.AreEqual("blocked by policy", unanswered.AdditionalProperties["block_reason_message"]);
    }
  }

  [TestMethod]
  public async Task GetDecisionAsync_ScoreRoundingAtScaleBounds_IsClamped()
  {
    const string ResponseJson = """
      {
        "answers": {
          "positive": { "type": "noul", "noul": 0.5, "confidence": 0.5 },
          "topic": { "type": "choice", "choice": "food", "confidence": 1.0, "probabilities": { "food": 1.0, "film": 0.0 } },
          "quality": {
            "type": "score",
            "score": 2.000001,
            "confidence": 1.0,
            "probabilities": { "0": 0.0, "1": 0.0, "2": 1.0 },
            "legend": { "0": "Poor", "1": "Fine", "2": "Great" }
          }
        }
      }
      """;
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, ResponseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    DecisionResponse response = await client.GetDecisionAsync(CreateThreeKindRequest());

    Assert.AreEqual(2d, ((ScoreDecisionAnswer)response.GetAnswer("quality")).Score);
  }

  [DataTestMethod]
  [DataRow("""{"answers":{"topic":{"type":"noul","noul":0.5,"confidence":0.5}}}""")]
  [DataRow("""{"answers":{"positive":{"type":"noul","noul":1.5,"confidence":0.5}}}""")]
  [DataRow("""{"answers":{"quality":{"type":"score","score":1.0,"confidence":1.0,"probabilities":{"7":1.0},"legend":{}}}}""")]
  [DataRow("""{"answers":{"quality":{"type":"score","score":1.0,"confidence":1.0,"probabilities":{"00":1.0},"legend":{}}}}""")]
  public async Task GetDecisionAsync_InvalidServiceAnswer_ThrowsInvalidOperation(string responseJson)
  {
    var transport = new InteractionsTestTransport((HttpStatusCode.OK, responseJson));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("gemini-decision-2");

    await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => client.GetDecisionAsync(CreateThreeKindRequest()));
  }

  [TestMethod]
  public async Task GetDecisionAsync_HttpError_PropagatesApiException()
  {
    var transport = new InteractionsTestTransport((HttpStatusCode.BadRequest, """{"error":{"message":"invalid model"}}"""));
    using var genaiClient = transport.CreateClient();
    using IDecisionClient client = genaiClient.AsIDecisionClient("bad-model");

    var ex = await Assert.ThrowsExceptionAsync<InteractionsApiException>(() => client.GetDecisionAsync(CreateThreeKindRequest()));
    Assert.AreEqual(400, ex.StatusCode);
    StringAssert.Contains(ex.Body, "invalid model");
  }

  [TestMethod]
  public async Task GetDecisionAsync_FromIDecisionsOverload_PassesCancellationToken()
  {
    var decisions = new Mock<IDecisions>();
    decisions
        .Setup(d => d.CreateAsync(It.IsAny<Native.CreateDecisionRequest>(), It.IsAny<NativeOptions?>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new NativeEnvelope { CreateDecisionResponseValue = new Native.CreateDecisionResponse() });

    using IDecisionClient client = decisions.Object.AsIDecisionClient("gemini-decision-2");
    using var cts = new CancellationTokenSource();

    var request = new DecisionRequest(new DecisionQuestion[] { new BinaryDecisionQuestion("q", "Valid?") })
    {
      Contents = new List<AIContent> { new TextContent("input") },
    };
    await client.GetDecisionAsync(request, cancellationToken: cts.Token);

    decisions.Verify(d => d.CreateAsync(It.IsAny<Native.CreateDecisionRequest>(), It.IsAny<NativeOptions?>(), cts.Token), Times.Once);
  }

  private static DecisionRequest CreateThreeKindRequest() =>
      new DecisionRequest(new DecisionQuestion[]
      {
        new BinaryDecisionQuestion("positive", "Is it positive?"),
        new ChoiceDecisionQuestion("topic", new[] { new DecisionCandidate("food", "Food"), new DecisionCandidate("film", "Film") }, "Topic?"),
        new ScoreDecisionQuestion("quality", new[]
        {
          new DecisionScoreLevel("bad", "Poor"),
          new DecisionScoreLevel("ok", "Fine"),
          new DecisionScoreLevel("good", "Great"),
        }, "Quality?"),
      })
      {
        Contents = new List<AIContent> { new TextContent("input") },
      };
}
