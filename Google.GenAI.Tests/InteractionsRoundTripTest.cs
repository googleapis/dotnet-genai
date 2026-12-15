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

using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Errors;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Models.Triggers;
using Google.GenAI.Interactions.Models.Webhooks;
using Google.GenAI.Interactions.Utils.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsRoundTripTest
{
    private const string WebhookJson =
        """{"uri":"https://hooks.example.test/a","state":"paused_for_review","subscribed_events":["interaction.completed","model.tuned"],"signing_secrets":[{"truncated_secret":"ab12","rotation":"auto"}],"future":{"nested":[1,"two",null]}}""";

    [TestMethod]
    public void Webhook_UnknownEnumValuesAndFieldsRoundTrip()
    {
        var webhook = JsonSerialization.Deserialize<Webhook>(WebhookJson)!;

        Assert.IsFalse(webhook.State!.IsKnown());
        Assert.AreEqual("paused_for_review", webhook.State.Value);
        Assert.AreSame(WebhookSubscribedEvent.InteractionCompleted, webhook.SubscribedEvents[0]);
        Assert.IsFalse(webhook.SubscribedEvents[1].IsKnown());
        Assert.AreEqual("model.tuned", webhook.SubscribedEvents[1].Value);
        Assert.AreEqual("auto", webhook.SigningSecrets!.Single().UnknownFields!["rotation"].GetString());
        Assert.AreEqual(3, webhook.UnknownFields!["future"].GetProperty("nested").GetArrayLength());
        JsonAssert.AreEqual(WebhookJson, JsonSerialization.Serialize(webhook));
    }

    [TestMethod]
    public async Task Webhooks_UnknownEnumValuesAndFieldsRoundTripOverTheWire()
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.OK, WebhookJson), (HttpStatusCode.OK, WebhookJson));
        using var client = transport.CreateClient();

        var webhook = (await client.Webhooks.GetAsync("wh_1")).Webhook!;
        await client.Webhooks.CreateAsync(new WebhookInput
        {
            Uri = webhook.Uri,
            SubscribedEvents = webhook.SubscribedEvents,
            UnknownFields = webhook.UnknownFields,
        });

        Assert.AreEqual("paused_for_review", webhook.State!.Value);
        JsonAssert.AreEqual(
            """{"uri":"https://hooks.example.test/a","subscribed_events":["interaction.completed","model.tuned"],"future":{"nested":[1,"two",null]}}""",
            transport.Requests[1].Body);
    }

    [TestMethod]
    public async Task Triggers_UnknownStatusIsKeptOnRead()
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.OK,
            """{"id":"trg_1","schedule":"@daily","time_zone":"UTC","status":"draining","interaction":{"agent":"agent-from-the-future"}}"""));
        using var client = transport.CreateClient();

        var trigger = (await client.Triggers.GetAsync("trg_1")).Trigger!;

        Assert.IsFalse(trigger.Status!.IsKnown());
        Assert.AreEqual(TriggerStatus.Of("draining"), trigger.Status);
        Assert.IsFalse(trigger.Interaction.Agent.IsKnown());
        Assert.AreEqual("agent-from-the-future", trigger.Interaction.Agent.Value);
        Assert.IsFalse(TriggerStatus.Values().Any(value => value.Value == "draining"));
    }

    [TestMethod]
    public void Content_UnknownMemberRoundTrips()
    {
        const string json = """{"type":"hologram","frames":[{"depth":1.5}],"label":null}""";

        var content = JsonSerialization.Deserialize<Content>(json)!;

        Assert.IsTrue(content.IsUnknown());
        Assert.AreEqual(ContentType.Unknown, content.Type);
        Assert.IsNull(content.TextContent);
        Assert.AreEqual("hologram", content.UnknownRaw!.Value.GetProperty("type").GetString());
        JsonAssert.AreEqual(json, JsonSerialization.Serialize(content));
    }

    [TestMethod]
    public async Task Interaction_UnknownStepsRoundTripOverTheWire()
    {
        const string json =
            """{"id":"int_1","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"hi"},{"type":"hologram","frames":[]}]},{"type":"future_step","payload":{"k":[1,2]}}]}""";
        var transport = new InteractionsTestTransport((HttpStatusCode.OK, json));
        using var client = transport.CreateClient();

        var interaction = (await client.Interactions.GetAsync("int_1")).Interaction!;

        var steps = interaction.Steps!;
        Assert.AreEqual(2, steps.Count);
        var content = steps[0].ModelOutputStep!.Content!;
        Assert.AreEqual("hi", content[0].TextContent!.Text);
        Assert.IsTrue(content[1].IsUnknown());
        Assert.IsTrue(steps[1].IsUnknown());
        Assert.AreEqual(StepType.Unknown, steps[1].Type);
        Assert.AreEqual(2, steps[1].UnknownRaw!.Value.GetProperty("payload").GetProperty("k").GetArrayLength());
        JsonAssert.AreEqual(
            JsonNode.Parse(json)!["steps"]!.ToJsonString(),
            JsonNode.Parse(JsonSerialization.Serialize(interaction))!["steps"]!.ToJsonString());
    }

    [TestMethod]
    public async Task ErrorBody_MatchingTheSchemaKeepsUnknownFields()
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.NotFound,
            """{"error":{"code":"not_found","message":"gone","retry_hint":{"after":3}},"trace_id":"t-1"}"""));
        using var client = transport.CreateClient();

        var error = await Assert.ThrowsExceptionAsync<GetInteractionByIdClientError>(
            () => client.Interactions.GetAsync("int_1"));

        Assert.IsNull(error.DeserializationException);
        StringAssert.StartsWith(error.Message, "gone");
        Assert.AreEqual("not_found", error.Payload.Error.Code);
        Assert.AreEqual(3, error.Payload.Error.UnknownFields!["retry_hint"].GetProperty("after").GetInt32());
        Assert.AreEqual("t-1", error.Payload.UnknownFields!["trace_id"].GetString());
    }

    [DataTestMethod]
    [DataRow(HttpStatusCode.BadRequest, "{}", null)]
    [DataRow(HttpStatusCode.BadRequest, """{"error":{"code":{"nested":"object"},"message":"boom"}}""", "boom")]
    [DataRow(HttpStatusCode.InternalServerError, "{}", null)]
    [DataRow(HttpStatusCode.BadGateway, """{"error":[1,2],"trace_id":"t-2"}""", null)]
    public async Task ErrorBody_ViolatingTheSchemaIsReadLeniently(HttpStatusCode status, string body, string? message)
    {
        var transport = new InteractionsTestTransport((status, body));
        using var client = transport.CreateClient();

        var thrown = await CaptureApiExceptionAsync(client.Interactions.GetAsync("int_1"));

        var (error, cause, unknownFields, response, rawBody) = thrown switch
        {
            GetInteractionByIdClientError e when (int)status < 500 =>
                (e.Payload.Error, e.DeserializationException, e.Payload.UnknownFields, e.Response, e.Body),
            GetInteractionByIdServerError e when (int)status >= 500 =>
                (e.Payload.Error, e.DeserializationException, e.Payload.UnknownFields, e.Response, e.Body),
            _ => throw new AssertFailedException($"Unexpected {thrown.GetType().Name} for {(int)status}"),
        };
        Assert.AreEqual(status, response.StatusCode);
        Assert.AreEqual(body, rawBody);
        Assert.IsNotNull(error);
        Assert.IsNull(error.Code);
        Assert.AreEqual(message, error.Message);
        StringAssert.StartsWith(thrown.Message, message ?? "API error occurred");
        Assert.IsInstanceOfType<JsonException>(cause!.InnerException);
        Assert.AreEqual(body.Contains("trace_id") ? "t-2" : null, unknownFields?["trace_id"].GetString());
    }

    [DataTestMethod]
    [DataRow(HttpStatusCode.BadRequest, "{\"error\": ")]
    [DataRow(HttpStatusCode.BadRequest, "plain text bad request")]
    [DataRow(HttpStatusCode.BadRequest, "")]
    [DataRow(HttpStatusCode.TooManyRequests, "[]")]
    [DataRow(HttpStatusCode.BadGateway, "<html><body>502 Bad Gateway</body></html>")]
    public async Task ErrorBody_WithoutATypedFormDegradesToTheDefaultError(HttpStatusCode status, string body)
    {
        var transport = new InteractionsTestTransport((status, body));
        using var client = transport.CreateClient();

        var thrown = await Assert.ThrowsExceptionAsync<InteractionsApiException>(() => client.Interactions.GetAsync("int_1"));

        Assert.AreEqual(status, thrown.Response.StatusCode);
        Assert.AreEqual(body, thrown.Body);
    }

    [DataTestMethod]
    [DataRow("/", null, "")]
    [DataRow("///", null, "")]
    [DataRow("///", 2, "?page_size=2")]
    public async Task FilesList_SlashOnlyPathListsEnvironmentRoot(string path, int? pageSize, string query)
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.OK, """{"files":[],"next_page_token":"n"}"""));
        using var client = transport.CreateClient();

        var response = await client.Environments.Files.ListAsync(
            "environments/env-1", new GetEnvironmentFilesOptions { Path = path, PageSize = pageSize });

        Assert.AreEqual("https://example.test/v1beta/environments/env-1/files" + query, transport.Single.Uri);
        Assert.AreEqual("n", response.GetEnvironmentFilesResponseValue!.NextPageToken);
    }

    private static async System.Threading.Tasks.Task<ApiException> CaptureApiExceptionAsync(Task operation)
    {
        try
        {
            await operation;
        }
        catch (ApiException error)
        {
            return error;
        }
        throw new AssertFailedException("The operation completed without an API error.");
    }
}
