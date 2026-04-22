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
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Components;
using Google.GenAI.Interactions.Models.Errors;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils;
using Google.GenAI.Interactions.Utils.Retries;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Model = Google.GenAI.Interactions.Models.Interactions.Model;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests
{
  [TestClass]
  [DoNotParallelize]
  public class InteractionsContinuationLifecycleTest
  {
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);
    private static readonly string Seed = InteractionsContinuationTestSupport.EncodeToken("caller");
    private static readonly string Checkpoint = InteractionsContinuationTestSupport.EncodeToken("checkpoint");
    private static readonly RetryConfig NoRetries = InteractionsContinuationTestSupport.NoRetries;

    [TestMethod]
    [DataRow("automatic", false)]
    [DataRow("automatic", true)]
    [DataRow("warning", false)]
    [DataRow("warning", true)]
    [DataRow("pass-through", false)]
    [DataRow("pass-through", true)]
    [DataRow("background", false)]
    [DataRow("agent", true)]
    [DataRow("unexpected", false)]
    [DataRow("unexpected", true)]
    public async Task DisposeBeforeFirstMoveReleasesOriginalResponse(string mode, bool withTimeout)
    {
      var body = new TrackedContent(Completed("first", Checkpoint) + Done);
      var raw = Reply(body);
      using var handler = new ReplyHandler((_, _) => Task.FromResult(raw));
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      CreateInteractionResponse response = await client.Interactions.CreateAsync(
          Body(mode), options: new CreateInteractionOptions
          {
            RetryConfig = NoRetries,
            AutomaticContinuation = AutomaticContinuation(mode),
            Timeout = withTimeout ? Budget : null,
          });

      Assert.AreSame(raw, response.HttpMeta.Response);
      var replacement = new TrackedContent("");
      using var replacementResponse = Reply(replacement);
      response.HttpMeta.Response = replacementResponse;

      var stream = response.InteractionSSEStreamEvent!;
      var first = stream.GetAsyncEnumerator();
      await first.DisposeAsync();
      Assert.IsFalse(await first.MoveNextAsync());
      await first.DisposeAsync();

      Assert.AreEqual(0, body.Reads);
      Assert.AreEqual(1, body.Disposals);
      Assert.AreEqual(0, replacement.Disposals);
      Assert.AreEqual(1, handler.Sends);
      await using var second = stream.GetAsyncEnumerator();
      Assert.IsFalse(await second.MoveNextAsync());
      Assert.AreEqual(1, handler.Sends);
    }

    [TestMethod]
    [DataRow(false, true, 2)]
    [DataRow(true, false, 3)]
    [DataRow(true, true, 3)]
    public async Task CompletedStreamCanOnlyBeDrainedOnce(bool seeded, bool withTimeout, int eventCount)
    {
      var body = new TrackedContent(Created("first") + (seeded ? Text("hello") : "") + Completed("first") + Done);
      using var handler = new ReplyHandler((send, _) => Task.FromResult(Reply(send == 1
          ? body : new TrackedContent(Created("duplicate") + Text("hello") + Completed("duplicate") + Done))));
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      var response = await client.Interactions.CreateAsync(
          Body(seed: seeded ? Seed : null), options: new CreateInteractionOptions
          {
            RetryConfig = NoRetries,
            Timeout = withTimeout ? Budget : null,
          });

      var events = await EventKinds(response.InteractionSSEStreamEvent!);
      Assert.AreEqual(eventCount, events.Count);
      CollectionAssert.AreEqual(
          seeded ? new[] { "interaction.created", "step.delta", "interaction.completed" }
                 : new[] { "interaction.created", "interaction.completed" },
          events);
      Assert.AreEqual(0, (await EventKinds(response.InteractionSSEStreamEvent!)).Count);
      Assert.AreEqual(1, body.Reads);
      Assert.AreEqual(1, body.Disposals);
      Assert.AreEqual(1, handler.Sends);
    }

    [TestMethod]
    [DataRow("warning")]
    [DataRow("pass-through")]
    [DataRow("unexpected")]
    public async Task TerminalMoveReleasesResponseAndOnlyWarnsWhenEligible(string mode)
    {
      InteractionsContinuation.ResetIncompleteContinuationWarningForTesting();
      try
      {
        var content = new TrackedContent(Completed("first", Checkpoint) + Done);
        using var handler = new ReplyHandler((_, _) => Task.FromResult(Reply(content)));
        using var client = InteractionsContinuationTestSupport.MakeClient(handler);
        var response = await client.Interactions.CreateAsync(
            Body(mode), options: new CreateInteractionOptions
            {
              RetryConfig = NoRetries,
              AutomaticContinuation = AutomaticContinuation(mode),
              Timeout = Budget,
            });
        await using var reader = response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
        Assert.IsTrue(await reader.MoveNextAsync());
        Assert.AreEqual(0, content.Disposals);
        Assert.IsFalse(await reader.MoveNextAsync());
        Assert.AreEqual(1, content.Disposals);
        Assert.AreEqual(mode == "warning", InteractionsContinuation.IncompleteContinuationWarnedForTesting);
        Assert.AreEqual(1, handler.Sends);
      }
      finally
      {
        InteractionsContinuation.ResetIncompleteContinuationWarningForTesting();
      }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateMoveReleasesUnreadResponse(bool laterHop)
    {
      double now = 0;
      Func<double> realClock = InteractionsContinuation.MonotonicSeconds;
      InteractionsContinuation.MonotonicSeconds = () => now;
      try
      {
        var firstBody = new TrackedContent(Completed("first", Checkpoint) + Done);
        var unread = new TrackedContent(Completed("second") + Done);
        using var handler = new ReplyHandler((send, _) =>
        {
          if (send == 2)
          {
            Assert.AreEqual(1, firstBody.Disposals);
            now = Budget.TotalSeconds + 1;
          }
          return Task.FromResult(Reply(send == 1 && laterHop ? firstBody : unread));
        });
        using var client = InteractionsContinuationTestSupport.MakeClient(handler);
        var response = await client.Interactions.CreateAsync(
            Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget });
        await using var reader = response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
        if (laterHop)
        {
          Assert.IsTrue(await reader.MoveNextAsync());
          var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
              () => reader.MoveNextAsync().AsTask());
          Assert.IsInstanceOfType<ContinuationTimeoutException>(error.InnerException);
          Assert.AreEqual(Checkpoint, error.ContinuationToken);
          Assert.AreEqual("first", error.InteractionId);
        }
        else
        {
          now = Budget.TotalSeconds + 1;
          await Assert.ThrowsExceptionAsync<ContinuationTimeoutException>(() => reader.MoveNextAsync().AsTask());
        }
        Assert.AreEqual(0, unread.Reads);
        Assert.AreEqual(1, unread.Disposals);
        Assert.AreEqual(laterHop ? 2 : 1, handler.Sends);
        Assert.IsFalse(await reader.MoveNextAsync());
      }
      finally
      {
        InteractionsContinuation.MonotonicSeconds = realClock;
      }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ContinuationReleasesAnUnexpectedPrivateResponse(bool requestedStream)
    {
      var first = requestedStream
          ? new TrackedContent(Completed("first", Checkpoint) + Done)
          : new TrackedContent(JsonInteraction("first", Checkpoint), "application/json");
      var second = requestedStream
          ? new TrackedContent(JsonInteraction("second"), "application/json")
          : new TrackedContent(Completed("second") + Done);
      var firstResponse = Reply(first);
      var secondResponse = Reply(second);
      using var handler = new ReplyHandler((send, _) =>
      {
        Assert.IsTrue(send <= 2);
        return Task.FromResult(send == 1 ? firstResponse : secondResponse);
      });
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      if (requestedStream)
      {
        var response = await client.Interactions.CreateAsync(
            Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget });
        CollectionAssert.AreEqual(new[] { "interaction.completed" }, await EventKinds(response.InteractionSSEStreamEvent!));
        Assert.AreEqual(1, first.Disposals);
      }
      else
      {
        var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
            () => client.Interactions.CreateAsync(
                Body("unexpected"), options: new CreateInteractionOptions
                {
                  RetryConfig = NoRetries,
                  Timeout = Budget,
                }));
        Assert.IsInstanceOfType<InvalidOperationException>(error.InnerException);
        Assert.AreEqual(Checkpoint, error.ContinuationToken);
        Assert.AreEqual("first", error.InteractionId);
        Assert.AreEqual(0, first.Disposals);
        firstResponse.Dispose();
        Assert.AreEqual(0, second.Reads);
      }
      Assert.AreEqual(1, second.Disposals);
      Assert.AreEqual(2, handler.Sends);
    }

    [TestMethod]
    public async Task UnaryContinuationReleasesLaterHopsAndKeepsTheFirst()
    {
      var interactions = new[] { JsonInteraction("first", Checkpoint), JsonInteraction("second") };
      var requestBodies = new[] { new TrackedContent("{}", "application/json"), new TrackedContent("{}", "application/json") };
      var responseBodies = new[]
      {
        new TrackedContent(interactions[0], "application/json"),
        new TrackedContent(interactions[1], "application/json"),
      };
      int sends = 0;
      Task<CreateInteractionResponse> Send(CreateInteractionRequest request, RetryConfig? retryConfig, CancellationToken token)
      {
        int hop = sends++;
        return Task.FromResult(new CreateInteractionResponse
        {
          HttpMeta = new HTTPMetadata
          {
            Request = new HttpRequestMessage(HttpMethod.Post, "https://example.test") { Content = requestBodies[hop] },
            Response = Reply(responseBodies[hop]),
          },
          Interaction = Interactions.Utils.Json.JsonSerialization.Deserialize<Interaction>(interactions[hop]),
        });
      }

      var response = await InteractionsContinuation.CreateAsync(
          Send, Body("unexpected"), apiVersion: null, NoRetries, CancellationToken.None,
          automaticContinuation: null, timeout: null);

      Assert.AreEqual("completed", response.Interaction!.Status.Value);
      CollectionAssert.AreEqual(new[] { "first", "second" }, response.Interaction.ContinuationIds);
      Assert.AreEqual(2, sends);
      CollectionAssert.AreEqual(new[] { 0, 1 }, new[] { responseBodies[0].Disposals, responseBodies[1].Disposals });
      CollectionAssert.AreEqual(new[] { 0, 1 }, new[] { requestBodies[0].Disposals, requestBodies[1].Disposals });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FailedAcquisitionPreservesErrorAndReleasesResources(bool laterHop)
    {
      var failure = new ContinuationTimeoutException("Acquisition failed.");
      var brokenStream = new ScriptedStream(onOpen: () => throw failure);
      var content = new TrackedContent("", disposeError: new IOException("Content cleanup failed."));
      var raw = Reply(content);
      var tokens = new List<CancellationToken>();
      using var caller = new CancellationTokenSource();
      var firstEvent = StreamEvent(Completed("first", Checkpoint));
      var stream = await CreateInjectedAsync((_, _, token) =>
      {
        tokens.Add(token);
        return Task.FromResult(laterHop && tokens.Count == 1
            ? Envelope(new ScriptedStream(firstEvent), Reply(new TrackedContent("")))
            : Envelope(brokenStream, raw));
      }, caller.Token, mode: laterHop ? "automatic" : "pass-through");
      if (laterHop)
      {
        await using var reader = stream.GetAsyncEnumerator();
        Assert.IsTrue(await reader.MoveNextAsync());
        var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
            () => reader.MoveNextAsync().AsTask());
        Assert.AreSame(failure, error.InnerException);
        Assert.AreEqual(Checkpoint, error.ContinuationToken);
        Assert.AreEqual("first", error.InteractionId);
      }
      else
      {
        Assert.AreSame(failure, Assert.ThrowsException<ContinuationTimeoutException>(
            () => stream.GetAsyncEnumerator()));
        await using var loser = stream.GetAsyncEnumerator();
        Assert.IsFalse(await loser.MoveNextAsync());
      }
      Assert.AreEqual(1, content.Disposals);
      Assert.AreEqual(laterHop ? 2 : 1, tokens.Count);
      foreach (CancellationToken token in tokens)
      {
        AssertDisposed(token);
      }
      _ = caller.Token.WaitHandle;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ThrowingInnerDisposalReleasesResponseAndTimeout(bool afterMove)
    {
      var failure = new InvalidOperationException("Enumerator cleanup failed.");
      var content = new TrackedContent("");
      CancellationToken hopToken = default;
      var disposing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var scripted = new ScriptedStream(onDispose: async () =>
      {
        _ = hopToken.WaitHandle;
        disposing.SetResult();
        await finish.Task;
        _ = hopToken.WaitHandle;
        throw failure;
      });
      var stream = await CreateInjectedAsync((_, _, token) =>
      {
        hopToken = token;
        return Task.FromResult(Envelope(scripted, Reply(content)));
      }, mode: "pass-through");
      var reader = stream.GetAsyncEnumerator();
      Task operation = afterMove ? reader.MoveNextAsync().AsTask() : reader.DisposeAsync().AsTask();
      try
      {
        await disposing.Task.WaitAsync(Bound);
        Assert.AreEqual(0, content.Disposals);
        _ = hopToken.WaitHandle;
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => reader.MoveNextAsync().AsTask());
        await Assert.ThrowsExceptionAsync<NotSupportedException>(() => reader.DisposeAsync().AsTask());
      }
      finally
      {
        finish.TrySetResult();
      }
      if (afterMove)
      {
        await operation.WaitAsync(Bound);
        Assert.IsFalse(await (Task<bool>)operation);
      }
      else
      {
        Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => operation.WaitAsync(Bound)));
      }
      AssertDisposed(hopToken);
      Assert.AreEqual(1, content.Disposals);
      Assert.AreEqual(1, scripted.Disposals);
      Assert.IsFalse(await reader.MoveNextAsync());
      await reader.DisposeAsync();
      Assert.AreEqual(1, scripted.Disposals);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DisposalAtAutomaticYieldPropagatesResponseFailure(bool laterHop)
    {
      var cleanupError = new IOException("Active response cleanup failed.");
      var active = new TrackedContent(Created(laterHop ? "second" : "first"), disposeError: cleanupError);
      var first = laterHop
          ? new TrackedContent(Completed("first", Checkpoint) + Done, disposeError: new IOException("Ended response cleanup failed."))
          : active;
      using var handler = new ReplyHandler((send, _) => Task.FromResult(Reply(send == 1 ? first : active)));
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      var response = await client.Interactions.CreateAsync(
          Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget });
      await using var reader = response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      Assert.IsTrue(await reader.MoveNextAsync());
      if (laterHop)
      {
        Assert.AreEqual("first", reader.Current.Data!.InteractionCompletedEvent!.Interaction.Id);
        Assert.IsTrue(await reader.MoveNextAsync());
        Assert.AreEqual(1, first.Disposals);
      }
      Assert.AreEqual(laterHop ? "second" : "first", reader.Current.Data!.InteractionCreatedEvent!.Interaction.Id);
      Assert.AreEqual(0, active.Disposals);

      Assert.AreSame(cleanupError, await Assert.ThrowsExceptionAsync<IOException>(() => reader.DisposeAsync().AsTask()));

      Assert.AreEqual(1, active.Disposals);
      Assert.IsFalse(await reader.MoveNextAsync());
      await reader.DisposeAsync();
      Assert.AreEqual(1, active.Disposals);
      Assert.AreEqual(laterHop ? 2 : 1, handler.Sends);
    }

    [TestMethod]
    public async Task AutomaticEofSuppressesResponseCleanupFailure()
    {
      var body = new TrackedContent(Completed("first") + Done, disposeError: new IOException("Response cleanup failed."));
      using var handler = new ReplyHandler((_, _) => Task.FromResult(Reply(body)));
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      var response = await client.Interactions.CreateAsync(
          Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget });
      await using var reader = response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      Assert.IsTrue(await reader.MoveNextAsync());
      Assert.AreEqual(0, body.Disposals);

      Assert.IsFalse(await reader.MoveNextAsync());
      Assert.AreEqual(1, body.Disposals);
      Assert.IsFalse(await reader.MoveNextAsync());
      await reader.DisposeAsync();
      Assert.AreEqual(1, body.Disposals);
      Assert.AreEqual(1, handler.Sends);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AutomaticMoveFailureAfterYieldKeepsOriginalError(bool cancellation)
    {
      using var caller = new CancellationTokenSource();
      Exception failure = cancellation
          ? new OperationCanceledException(caller.Token)
          : new InvalidOperationException("Read failed.");
      var content = new TrackedContent("", disposeError: new IOException("Response cleanup failed."));
      CancellationToken hopToken = default;
      int moves = 0;
      var scripted = new ScriptedStream(StreamEvent(Created("first")), onMove: () =>
          ++moves == 1 ? new ValueTask<bool>(true) : throw failure);
      var stream = await CreateInjectedAsync((_, _, token) =>
      {
        hopToken = token;
        return Task.FromResult(Envelope(scripted, Reply(content)));
      }, caller.Token);
      await using var reader = stream.GetAsyncEnumerator();
      Assert.IsTrue(await reader.MoveNextAsync());
      if (cancellation)
      {
        caller.Cancel();
        Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => reader.MoveNextAsync().AsTask()));
      }
      else
      {
        Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => reader.MoveNextAsync().AsTask()));
      }

      Assert.AreEqual(1, content.Disposals);
      Assert.AreEqual(1, scripted.Disposals);
      AssertDisposed(hopToken);
      Assert.IsFalse(await reader.MoveNextAsync());
      await reader.DisposeAsync();
      Assert.AreEqual(1, content.Disposals);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PendingBypassMoveRetainsOwnershipThroughCancellation(bool cancelCaller)
    {
      using var caller = new CancellationTokenSource();
      using var enumeration = new CancellationTokenSource();
      var content = new TrackedContent("");
      var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      var cancelled = cancelCaller ? caller : enumeration;
      var failure = new OperationCanceledException(cancelled.Token);
      var scripted = new ScriptedStream(
          onMove: () =>
          {
            started.TrySetResult();
            return new ValueTask<bool>(pending.Task);
          },
          onDispose: () => throw new IOException("Enumerator cleanup failed."));
      var stream = await CreateInjectedAsync((_, _, _) =>
          Task.FromResult(Envelope(scripted, Reply(content))), caller.Token, mode: "pass-through");
      var reader = stream.GetAsyncEnumerator(enumeration.Token);
      Task<bool> move = reader.MoveNextAsync().AsTask();
      try
      {
        await started.Task.WaitAsync(Bound);
        await Assert.ThrowsExceptionAsync<NotSupportedException>(() => reader.DisposeAsync().AsTask());
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => reader.MoveNextAsync().AsTask().WaitAsync(Bound));
        Assert.AreEqual(0, content.Disposals);
      }
      finally
      {
        cancelled.Cancel();
        pending.TrySetException(failure);
      }
      Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<OperationCanceledException>(
          () => move.WaitAsync(Bound)));
      Assert.AreEqual(1, content.Disposals);
      Assert.AreEqual(1, scripted.Disposals);
      Assert.IsFalse(await reader.MoveNextAsync());
      await reader.DisposeAsync();
    }

    [TestMethod]
    public async Task DisposingCompetingAcquisitionLeavesWinnerInControl()
    {
      var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var content = new TrackedContent("");
      int sends = 0;
      var scripted = new ScriptedStream(StreamEvent(Completed("first")), onOpen: () =>
      {
        if (entered.TrySetResult())
        {
          release.Task.WaitAsync(Bound).GetAwaiter().GetResult();
        }
      });
      var stream = await CreateInjectedAsync((_, _, _) =>
      {
        Interlocked.Increment(ref sends);
        return Task.FromResult(Envelope(scripted, Reply(content)));
      }, mode: "automatic", withTimeout: false);
      Task<IAsyncEnumerator<InteractionSSEStreamEvent>> winner = Task.Run(() => stream.GetAsyncEnumerator());
      try
      {
        await entered.Task.WaitAsync(Bound);
        await using var loser = await Task.Run(() => stream.GetAsyncEnumerator()).WaitAsync(Bound);
        await loser.DisposeAsync();
        Assert.IsFalse(await loser.MoveNextAsync());
        Assert.AreEqual(0, scripted.Disposals);
        Assert.AreEqual(0, content.Disposals);
      }
      finally
      {
        release.TrySetResult();
      }
      await using var reader = await winner.WaitAsync(Bound);
      Assert.IsTrue(await reader.MoveNextAsync());
      Assert.IsFalse(await reader.MoveNextAsync());
      Assert.AreEqual(1, sends);
      Assert.AreEqual(1, scripted.Acquisitions);
      Assert.AreEqual(1, scripted.Disposals);
      Assert.AreEqual(1, content.Disposals);
    }

    [TestMethod]
    [DataRow("warning")]
    [DataRow("pass-through")]
    public async Task ReaderSetupFailureReleasesResponse(string mode)
    {
      var failure = new InvalidOperationException("Cannot open content stream.");
      var content = new TrackedContent("", readError: failure);
      using var handler = new ReplyHandler((_, _) => Task.FromResult(Reply(content)));
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      var response = await client.Interactions.CreateAsync(
          Body(mode), options: new CreateInteractionOptions
          {
            RetryConfig = NoRetries,
            AutomaticContinuation = false,
            Timeout = Budget,
          });
      await using var reader = response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<InvalidOperationException>(
          () => reader.MoveNextAsync().AsTask()));
      Assert.AreEqual(1, content.Reads);
      Assert.AreEqual(1, content.Disposals);
      Assert.IsFalse(await reader.MoveNextAsync());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OnlyTransportSubclassResumesFromCheckpoint(bool apiError)
    {
      var failure = new TransportException();
      var first = new TrackedContent(Created("first") + Text("before") + Completed("first", Checkpoint) + Done);
      var errorContent = new TrackedContent(
          """{"error":{"code":400,"message":"Rejected.","status":"INVALID_ARGUMENT"}}""", "application/json");
      var errorResponse = Reply(errorContent, HttpStatusCode.BadRequest);
      var requested = new List<(string? Token, string? Previous)>();
      using var handler = new ReplyHandler(async (send, request) =>
      {
        using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        var body = document.RootElement;
        requested.Add((Field(body, "continuation_token"), Field(body, "previous_interaction_id")));
        if (send == 1)
        {
          return Reply(first);
        }
        if (send == 2)
        {
          if (apiError)
          {
            return errorResponse;
          }
          throw failure;
        }
        Assert.AreEqual(3, send);
        return Reply(new TrackedContent(Created("second") + Text("after") + Completed("second") + Done));
      });
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      try
      {
        var response = await client.Interactions.CreateAsync(
            Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget });
        var events = new List<string>();
        if (apiError)
        {
          var interrupted = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
              () => CollectEvents(response.InteractionSSEStreamEvent!, events));
          var typed = (CreateInteractionClientError)interrupted.InnerException!;
          Assert.AreSame(errorResponse, typed.Response);
          Assert.AreSame(errorResponse, typed.Payload.HttpMeta.Response);
          Assert.AreEqual(0, errorContent.Disposals);
          Assert.AreEqual(400, interrupted.StatusCode);
          Assert.AreEqual(Checkpoint, interrupted.ContinuationToken);
          Assert.AreEqual("first", interrupted.InteractionId);
          CollectionAssert.AreEqual(new[] { "first" }, new List<string>(interrupted.ContinuationIds));
        }
        else
        {
          await CollectEvents(response.InteractionSSEStreamEvent!, events);
        }

        CollectionAssert.AreEqual(
            apiError ? new[] { "interaction.created:first", "step.delta:before", "interaction.completed:first" }
                     : new[] { "interaction.created:first", "step.delta:before", "interaction.completed:first",
                               "interaction.created:second", "step.delta:after", "interaction.completed:second" },
            events);
        Assert.AreEqual((null, null), requested[0]);
        Assert.AreEqual((Checkpoint, "first"), requested[1]);
        Assert.AreEqual(apiError ? 2 : 3, handler.Sends);
        if (!apiError)
        {
          Assert.AreEqual(requested[1], requested[2]);
        }
      }
      finally
      {
        errorResponse.Dispose();
      }
    }

    [TestMethod]
    public async Task FirstSendPropagatesTransportSubclassUnchanged()
    {
      var failure = new TransportException();
      using var handler = new ReplyHandler((_, _) => throw failure);
      using var client = InteractionsContinuationTestSupport.MakeClient(handler);
      Assert.AreSame(failure, await Assert.ThrowsExceptionAsync<TransportException>(
          () => client.Interactions.CreateAsync(
              Body(), options: new CreateInteractionOptions { RetryConfig = NoRetries, Timeout = Budget })));
      Assert.AreEqual(1, handler.Sends);
    }

    [TestMethod]
    public void ClassifierUnwrapsOnceAndExcludesApiErrors()
    {
      using var request = new HttpRequestMessage();
      using var response = new HttpResponseMessage(HttpStatusCode.BadRequest);
      var transport = new TransportException();
      var api = new GaosApiException("Rejected.", request, response, "");
      Assert.IsFalse(InteractionsContinuation.IsConnectionError(new Retries.RetryableException(response)));
      Assert.IsFalse(InteractionsContinuation.IsConnectionError(
          new Retries.RetryableException(new Retries.RetryableException(transport))));
      foreach (Exception error in new Exception[] { api, new ApiException("Rejected."), new InvalidOperationException() })
      {
        Assert.IsFalse(InteractionsContinuation.IsConnectionError(error));
        Assert.IsFalse(InteractionsContinuation.IsConnectionError(new Retries.RetryableException(error)));
      }
      foreach (Exception error in new Exception[]
      {
        transport, new HttpRequestException(), new IOException(), new SocketException(),
        new OperationCanceledException(),
      })
      {
        Assert.IsTrue(InteractionsContinuation.IsConnectionError(error));
        Assert.IsTrue(InteractionsContinuation.IsConnectionError(new Retries.RetryableException(error)));
      }
    }

    private static async Task<IAsyncEnumerable<InteractionSSEStreamEvent>> CreateInjectedAsync(
        Func<CreateInteractionRequest, RetryConfig?, CancellationToken, Task<CreateInteractionResponse>> send,
        CancellationToken cancellationToken = default, string mode = "automatic", bool withTimeout = true)
    {
      var response = await InteractionsContinuation.CreateAsync(
          send, Body(mode), apiVersion: null, NoRetries, cancellationToken, AutomaticContinuation(mode),
          withTimeout ? Budget : null);
      return response.InteractionSSEStreamEvent!;
    }

    private static CreateInteractionRequestBody Body(string mode = "automatic", string? seed = null)
    {
      if (mode == "agent")
      {
        return CreateInteractionRequestBody.CreateCreateAgentInteraction(
            new CreateAgentInteraction { Agent = "sample-agent", Input = "hello", Stream = true });
      }
      return CreateInteractionRequestBody.CreateCreateModelInteraction(new CreateModelInteraction
      {
        Model = Model.Of("sample-model"),
        Input = "hello",
        Stream = mode != "unexpected",
        Background = mode == "background" ? true : null,
        ContinuationToken = mode == "pass-through" ? Seed : seed,
      });
    }

    private static bool? AutomaticContinuation(string mode) =>
        mode is "warning" or "pass-through" ? false : null;

    private static CreateInteractionResponse Envelope(
        IAsyncEnumerable<InteractionSSEStreamEvent> stream, HttpResponseMessage raw) =>
        new CreateInteractionResponse
        {
          HttpMeta = new HTTPMetadata { Response = raw },
          InteractionSSEStreamEvent = stream,
        };

    private static HttpResponseMessage Reply(HttpContent body, HttpStatusCode status = HttpStatusCode.OK) =>
        new HttpResponseMessage(status) { Content = body };

    private static string Created(string id) =>
        "data: {\"event_type\":\"interaction.created\",\"interaction\":" +
        "{\"id\":\"" + id + "\",\"status\":\"in_progress\"}}\n\n";

    private static string Text(string text) =>
        "data: {\"event_type\":\"step.delta\",\"index\":0,\"delta\":{\"type\":\"text\",\"text\":\"" +
        text + "\"}}\n\n";

    private static string JsonInteraction(string id, string? checkpoint = null) =>
        "{\"id\":\"" + id + "\",\"status\":\"" + (checkpoint == null
            ? "completed\"" : "requires_continuation\",\"continuation_token\":\"" + checkpoint + "\"") + "}";

    private static string Completed(string id, string? checkpoint = null) =>
        "data: {\"event_type\":\"interaction.completed\",\"interaction\":" + JsonInteraction(id, checkpoint) + "}\n\n";

    private const string Done = "data: [DONE]\n\n";

    private static InteractionSSEStreamEvent StreamEvent(string wire) =>
        new InteractionSSEStreamEvent
        {
          Data = JsonSerializer.Deserialize(wire.Substring(6).Trim(),
              Interactions.Utils.Json.JsonOptions.GetTypeInfo<InteractionSSEEvent>())
              ?? throw new InvalidOperationException("Missing event data."),
        };

    private static string? Field(JsonElement body, string field) =>
        body.TryGetProperty(field, out JsonElement value) ? value.GetString() : null;

    private static async Task<List<string>> EventKinds(IAsyncEnumerable<InteractionSSEStreamEvent> stream)
    {
      var kinds = new List<string>();
      await foreach (var item in stream)
      {
        kinds.Add(item.Data!.Type.Value);
      }
      return kinds;
    }

    private static async Task CollectEvents(IAsyncEnumerable<InteractionSSEStreamEvent> stream, List<string> events)
    {
      await foreach (var item in stream)
      {
        var data = item.Data!;
        string? detail = data.InteractionCreatedEvent?.Interaction?.Id
            ?? data.InteractionCompletedEvent?.Interaction?.Id
            ?? data.StepDelta?.GetDeltaText()?.Text;
        events.Add(data.Type.Value + ":" + detail);
      }
    }

    private static void AssertDisposed(CancellationToken token) =>
        Assert.ThrowsException<ObjectDisposedException>(() => _ = token.WaitHandle);

    private sealed class TransportException : HttpRequestException
    {
    }

    private sealed class ReplyHandler : HttpMessageHandler
    {
      private readonly Func<int, HttpRequestMessage, Task<HttpResponseMessage>> _reply;
      private int _sends;

      public int Sends => _sends;

      public ReplyHandler(Func<int, HttpRequestMessage, Task<HttpResponseMessage>> reply) => _reply = reply;

      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
          _reply(Interlocked.Increment(ref _sends), request);
    }

    private sealed class TrackedContent : HttpContent
    {
      private readonly byte[] _body;
      private readonly Exception? _readError;
      private readonly Exception? _disposeError;

      public int Reads { get; private set; }
      public int Disposals { get; private set; }

      public TrackedContent(string body, string mediaType = "text/event-stream",
                            Exception? readError = null, Exception? disposeError = null)
      {
        _body = Encoding.UTF8.GetBytes(body);
        _readError = readError;
        _disposeError = disposeError;
        Headers.ContentType = new MediaTypeHeaderValue(mediaType);
      }

      protected override Task<Stream> CreateContentReadStreamAsync()
      {
        Reads++;
        return _readError == null
            ? Task.FromResult<Stream>(new MemoryStream(_body, writable: false))
            : Task.FromException<Stream>(_readError);
      }

      protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
          stream.WriteAsync(_body, 0, _body.Length);

      protected override bool TryComputeLength(out long length)
      {
        length = _body.Length;
        return true;
      }

      protected override void Dispose(bool disposing)
      {
        if (disposing)
        {
          Disposals++;
        }
        base.Dispose(disposing);
        if (disposing && _disposeError != null)
        {
          throw _disposeError;
        }
      }
    }

    private sealed class ScriptedStream : IAsyncEnumerable<InteractionSSEStreamEvent>
    {
      private readonly InteractionSSEStreamEvent? _event;
      private readonly Action? _onOpen;
      private readonly Func<Task>? _onDispose;
      private readonly Func<ValueTask<bool>>? _onMove;
      private int _acquisitions;
      private int _disposals;

      public int Acquisitions => _acquisitions;
      public int Disposals => _disposals;

      public ScriptedStream(InteractionSSEStreamEvent? item = null, Action? onOpen = null,
                            Func<Task>? onDispose = null, Func<ValueTask<bool>>? onMove = null)
      {
        _event = item;
        _onOpen = onOpen;
        _onDispose = onDispose;
        _onMove = onMove;
      }

      public IAsyncEnumerator<InteractionSSEStreamEvent> GetAsyncEnumerator(CancellationToken cancellationToken = default)
      {
        Interlocked.Increment(ref _acquisitions);
        _onOpen?.Invoke();
        return new Reader(this);
      }

      private sealed class Reader : IAsyncEnumerator<InteractionSSEStreamEvent>
      {
        private readonly ScriptedStream _source;
        private bool _moved;

        public Reader(ScriptedStream source) => _source = source;

        public InteractionSSEStreamEvent Current => _source._event!;

        public ValueTask<bool> MoveNextAsync()
        {
          if (_source._onMove != null)
          {
            return _source._onMove();
          }
          bool hasEvent = !_moved && _source._event != null;
          _moved = true;
          return new ValueTask<bool>(hasEvent);
        }

        public async ValueTask DisposeAsync()
        {
          Interlocked.Increment(ref _source._disposals);
          if (_source._onDispose != null)
          {
            await _source._onDispose();
          }
        }
      }
    }
  }
}
