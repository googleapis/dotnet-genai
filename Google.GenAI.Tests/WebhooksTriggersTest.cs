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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Models.Triggers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

[TestClass]
public class WebhooksTriggersTest
{
    private const string TriggerJson =
        """{"id":"trg_1","schedule":"0 * * * *","time_zone":"UTC","status":"active","interaction":{"agent":"deep-research-preview-04-2026"},"consecutive_failure_count":2,"next_run_time":"2026-01-02T03:04:05Z"}""";

    private const string ExecutionJson =
        """{"id":"exe_1","trigger_id":"trg_1","status":"completed","interaction_id":"int_1","start_time":"2026-01-02T03:04:05Z"}""";

    [DataTestMethod]
    [DataRow(false, null, null)]
    [DataRow(true, null, null)]
    [DataRow(true, "{}", null)]
    [DataRow(true, """{"note":"hello"}""", "v1alpha")]
    public async Task PingAsync_SendsTheOptionalBodyOnlyWhenSet(bool withOptions, string? body, string? apiVersion)
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.OK, """{"delivered":true}"""));
        using var client = transport.CreateClient();
        PingWebhookOptions? options = withOptions
            ? new PingWebhookOptions
            {
                ApiVersion = apiVersion,
                Body = body == null
                    ? null
                    : new Google.GenAI.Interactions.Models.Webhooks.PingWebhookRequest
                    {
                        UnknownFields = JsonDocument.Parse(body).RootElement.EnumerateObject()
                            .ToDictionary(property => property.Name, property => property.Value.Clone()),
                    },
            }
            : null;

        var response = await client.Webhooks.PingAsync("wh_1", options);

        var sent = transport.Single;
        Assert.AreEqual(HttpMethod.Post, sent.Method);
        Assert.AreEqual($"https://example.test/{apiVersion ?? "v1beta"}/webhooks/wh_1:ping", sent.Uri);
        if (body == null)
        {
            Assert.IsNull(sent.Body);
        }
        else
        {
            Assert.AreEqual("application/json", sent.ContentType);
            JsonAssert.AreEqual(body, sent.Body);
        }
        Assert.IsTrue(response.WebhookPingResponse!.UnknownFields!["delivered"].GetBoolean());
    }

    [TestMethod]
    public async Task PingAsync_ReportsApiErrorsWithTheirBody()
    {
        const string error = """{"error":{"code":"not_found","message":"no webhook"}}""";
        var transport = new InteractionsTestTransport((HttpStatusCode.NotFound, error));
        using var client = transport.CreateClient();

        var thrown = await Assert.ThrowsExceptionAsync<Google.GenAI.Interactions.Models.Errors.InteractionsApiException>(
            () => client.Webhooks.PingAsync("wh_1"));

        Assert.AreEqual(HttpStatusCode.NotFound, thrown.Response.StatusCode);
        Assert.AreEqual(error, thrown.Body);
    }

    [TestMethod]
    public async Task Triggers_ListSendsFiltersAndReadsPage()
    {
        var transport = new InteractionsTestTransport(
            (HttpStatusCode.OK, "{\"triggers\":[" + TriggerJson + "],\"next_page_token\":\"page_2\"}"));
        using var client = transport.CreateClient();

        var response = await client.Triggers.ListAsync(
            new ListTriggersOptions { Filter = "status=active", PageSize = 5, PageToken = "page_1" });

        var sent = transport.Single;
        Assert.AreEqual(HttpMethod.Get, sent.Method);
        Assert.AreEqual(
            "https://example.test/v1beta/triggers?filter=status%3Dactive&page_size=5&page_token=page_1", sent.Uri);
        var page = response.ListTriggersResponseValue!;
        Assert.AreEqual("page_2", page.NextPageToken);
        AssertTrigger(page.Triggers!.Single());
    }

    [TestMethod]
    public async Task Triggers_CreateSendsBodyAndReadsTrigger()
    {
        var transport = new InteractionsTestTransport((HttpStatusCode.OK, TriggerJson));
        using var client = transport.CreateClient();

        var response = await client.Triggers.CreateAsync(new TriggerCreateParams
        {
            Schedule = "0 * * * *",
            TimeZone = "UTC",
            DisplayName = "hourly",
            MaxConsecutiveFailures = 3,
            Interaction = new CreateAgentInteraction { Agent = AgentOption.DeepResearchPreview042026, Input = "Summarize" },
        });

        var sent = transport.Single;
        Assert.AreEqual(HttpMethod.Post, sent.Method);
        Assert.AreEqual("https://example.test/v1beta/triggers", sent.Uri);
        Assert.AreEqual("application/json", sent.ContentType);
        JsonAssert.AreEqual(
            """{"schedule":"0 * * * *","time_zone":"UTC","display_name":"hourly","max_consecutive_failures":3,"interaction":{"agent":"deep-research-preview-04-2026","input":"Summarize"}}""",
            sent.Body);
        AssertTrigger(response.Trigger!);
    }

    [TestMethod]
    public async Task Triggers_GetUpdateAndDeleteAddressTheTrigger()
    {
        var transport = new InteractionsTestTransport(
            (HttpStatusCode.OK, TriggerJson),
            (HttpStatusCode.OK, TriggerJson.Replace("\"active\"", "\"paused\"")),
            (HttpStatusCode.OK, "{}"));
        using var client = transport.CreateClient();

        var got = await client.Triggers.GetAsync("trg_1", new GetTriggerOptions { ApiVersion = "v1alpha" });
        var updated = await client.Triggers.UpdateAsync(
            "trg_1", new TriggerUpdate { Status = TriggerUpdateStatus.Paused, DisplayName = "paused" });
        var deleted = await client.Triggers.DeleteAsync("trg_1");

        CollectionAssert.AreEqual(
            new[]
            {
                "GET https://example.test/v1alpha/triggers/trg_1",
                "PATCH https://example.test/v1beta/triggers/trg_1",
                "DELETE https://example.test/v1beta/triggers/trg_1",
            },
            transport.Requests.Select(r => $"{r.Method} {r.Uri}").ToArray());
        JsonAssert.AreEqual("""{"status":"paused","display_name":"paused"}""", transport.Requests[1].Body);
        Assert.IsNull(transport.Requests[0].Body);
        Assert.IsNull(transport.Requests[2].Body);
        AssertTrigger(got.Trigger!);
        Assert.AreSame(TriggerStatus.Paused, updated.Trigger!.Status);
        Assert.IsNotNull(deleted.Empty);
    }

    [TestMethod]
    public async Task Triggers_RunAndListExecutions()
    {
        var transport = new InteractionsTestTransport(
            (HttpStatusCode.OK, ExecutionJson.Replace("\"completed\"", "\"in_progress\"")),
            (HttpStatusCode.OK, "{\"trigger_executions\":[" + ExecutionJson + "],\"next_page_token\":\"next\"}"));
        using var client = transport.CreateClient();

        var run = await client.Triggers.RunAsync("trg_1");
        var executions = await client.Triggers.ListExecutionsAsync(
            "trg_1", new ListTriggerExecutionsOptions { PageSize = 1, PageToken = "start" });

        CollectionAssert.AreEqual(
            new[]
            {
                "POST https://example.test/v1beta/triggers/trg_1/executions",
                "GET https://example.test/v1beta/triggers/trg_1/executions?page_size=1&page_token=start",
            },
            transport.Requests.Select(r => $"{r.Method} {r.Uri}").ToArray());
        Assert.IsNull(transport.Requests[0].Body);
        Assert.AreEqual("exe_1", run.TriggerExecution!.Id);
        Assert.AreSame(TriggerExecutionStatus.InProgress, run.TriggerExecution.Status);
        var page = executions.ListTriggerExecutionsResponseValue!;
        Assert.AreEqual("next", page.NextPageToken);
        var execution = page.TriggerExecutions!.Single();
        Assert.AreEqual("trg_1", execution.TriggerId);
        Assert.AreEqual("int_1", execution.InteractionId);
        Assert.AreSame(TriggerExecutionStatus.Completed, execution.Status);
        Assert.AreEqual(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), execution.StartTime!.Value.ToUniversalTime());
    }

    private static void AssertTrigger(Trigger trigger)
    {
        Assert.AreEqual("trg_1", trigger.Id);
        Assert.AreEqual("0 * * * *", trigger.Schedule);
        Assert.AreEqual("UTC", trigger.TimeZone);
        Assert.AreSame(TriggerStatus.Active, trigger.Status);
        Assert.AreSame(AgentOption.DeepResearchPreview042026, trigger.Interaction.Agent);
        Assert.AreEqual(2, trigger.ConsecutiveFailureCount);
        Assert.AreEqual(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), trigger.NextRunTime!.Value.ToUniversalTime());
    }
}
