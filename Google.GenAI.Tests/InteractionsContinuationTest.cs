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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Errors;
using Google.GenAI.Interactions.Models.Interactions;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils;
using Google.GenAI.Interactions.Utils.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GenerationConfig = Google.GenAI.Interactions.Models.Interactions.GenerationConfig;
using Model = Google.GenAI.Interactions.Models.Interactions.Model;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests
{
  /// <summary>
  /// Unit tests for Interactions automatic continuation behaviors that are not covered by the
  /// shared cross-language conformance cases: the whole-call <c>timeout</c> (with a fake clock),
  /// request shaping without mutation, the opt-out warning and cancellation. Mirrors the Python
  /// SDK's <c>test_automatic_continuation.py</c>.
  /// </summary>
  [TestClass]
  public class InteractionsContinuationTest
  {
    /// <summary>A manual monotonic clock (seconds) for deadline tests.</summary>
    private sealed class FakeClock
    {
      public double Now { get; private set; } = 1000.0;
      public double Read() => Now;
      public void Advance(double seconds) => Now += seconds;
    }

    private Func<double> _realClock = default!;
    private FakeClock _clock = default!;

    [TestInitialize]
    public void SetUp()
    {
      _realClock = InteractionsContinuation.MonotonicSeconds;
      _clock = new FakeClock();
      InteractionsContinuation.MonotonicSeconds = _clock.Read;
      InteractionsContinuation.ResetIncompleteContinuationWarningForTesting();
    }

    [TestCleanup]
    public void TearDown()
    {
      InteractionsContinuation.MonotonicSeconds = _realClock;
      InteractionsContinuation.ResetIncompleteContinuationWarningForTesting();
    }

    private static string Token(string name) => InteractionsContinuationTestSupport.EncodeToken(name);

    private static string? TokenName(string? token) => InteractionsContinuationTestSupport.DecodeToken(token);

    private static CreateInteractionRequestBody Body(bool stream = false, Action<CreateModelInteraction>? configure = null)
    {
      var body = new CreateModelInteraction { Model = Model.Of("gemini-2.5-pro"), Input = "Hello" };
      if (stream)
      {
        body.Stream = true;
      }
      configure?.Invoke(body);
      return CreateInteractionRequestBody.CreateCreateModelInteraction(body);
    }

    private static Task<CreateInteractionResponse> Create(
        InteractionsContinuationTestSupport.FakeServer server,
        CreateInteractionRequestBody body,
        TimeSpan? timeout = null,
        bool? automaticContinuation = null,
        CancellationToken cancellationToken = default)
    {
      Client client = InteractionsContinuationTestSupport.MakeClient(server);
      return client.Interactions.CreateAsync(
          body,
          options: new CreateInteractionOptions
          {
            RetryConfig = InteractionsContinuationTestSupport.NoRetries,
            AutomaticContinuation = automaticContinuation,
            Timeout = timeout,
          },
          cancellationToken: cancellationToken);
    }

    private static async Task<(List<InteractionSSEStreamEvent> Events, Exception? Error)> Drain(
        CreateInteractionResponse response)
    {
      var events = new List<InteractionSSEStreamEvent>();
      try
      {
        await foreach (InteractionSSEStreamEvent ev in response.InteractionSSEStreamEvent!)
        {
          events.Add(ev);
        }
        return (events, null);
      }
      catch (Exception e)
      {
        return (events, e);
      }
    }

    #region CallDeadline

    [TestMethod]
    public void CallDeadline_BoundsNumericTimeoutOnly()
    {
      var deadline = new CallDeadline(TimeSpan.FromSeconds(10), clock: _clock.Read);
      Assert.AreEqual(TimeSpan.FromSeconds(10), deadline.HopTimeout);
      _clock.Advance(4);
      Assert.AreEqual(6.0, deadline.Remaining!.Value.TotalSeconds, 1e-9);
      Assert.AreEqual(6.0, deadline.HopTimeout!.Value.TotalSeconds, 1e-9);
      Assert.IsFalse(deadline.Expired);
      deadline.Check();
      _clock.Advance(7);
      Assert.IsTrue(deadline.Expired);
      Assert.AreEqual(TimeSpan.Zero, deadline.HopTimeout);
      Assert.ThrowsException<ContinuationTimeoutException>(() => deadline.Check());

      // No timeout or InfiniteTimeSpan never expires and sends nothing per hop.
      foreach (TimeSpan? infinite in new TimeSpan?[] { null, System.Threading.Timeout.InfiniteTimeSpan })
      {
        var unbounded = new CallDeadline(infinite, clock: _clock.Read);
        _clock.Advance(1_000_000);
        Assert.IsNull(unbounded.Timeout);
        Assert.IsNull(unbounded.Remaining);
        Assert.IsFalse(unbounded.Expired);
        Assert.IsNull(unbounded.HopTimeout);
        unbounded.Check();
      }

      // Disabled (opt-out / background / agent calls): the timeout is a plain per-request
      // timeout passed through unchanged, and the deadline never expires.
      var disabled = new CallDeadline(TimeSpan.FromSeconds(60), enabled: false, clock: _clock.Read);
      _clock.Advance(1_000_000);
      Assert.IsNull(disabled.Remaining);
      Assert.IsFalse(disabled.Expired);
      Assert.AreEqual(TimeSpan.FromSeconds(60), disabled.HopTimeout);
      disabled.Check();
    }

    [TestMethod]
    public void StreamContinuation_TimeoutRightAfterCheckpointFailsWithoutReconnect()
    {
      var state = new InteractionStreamContinuation();
      state.StartHop(streamOpened: true);
      state.Observe(Event("{\"event_type\":\"interaction.created\",\"interaction\":{\"id\":\"hop_1\",\"status\":\"in_progress\"}}"));
      state.Observe(Event("{\"event_type\":\"interaction.status_update\",\"interaction_id\":\"hop_1\"," +
                          $"\"status\":\"in_progress\",\"continuation_token\":\"{Token("tok_ckpt_1")}\"}}"));
      var error = Assert.ThrowsException<ContinuationInterruptedException>(
          () => state.EndHop(new ContinuationTimeoutException("expired")));
      Assert.AreEqual("tok_ckpt_1", TokenName(error.ContinuationToken));
      Assert.AreEqual("hop_1", error.InteractionId);
      Assert.IsInstanceOfType(error.InnerException, typeof(ContinuationTimeoutException));
    }

    private static InteractionSSEStreamEvent Event(string dataJson) =>
        JsonSerialization.Deserialize<InteractionSSEStreamEvent>("{\"data\":" + dataJson + "}")!;

    private static Interaction DeserializeInteraction(string json) =>
        JsonSerialization.Deserialize<Interaction>(json)!;

    #endregion

    #region Unary timeout

    private const string ThreeUnaryHops = @"[
      {""response"": {""id"": ""i1"", ""status"": ""requires_continuation"", ""token"": ""t1"", ""text"": ""A "", ""usage"": {""output"": 40}}},
      {""response"": {""id"": ""i2"", ""status"": ""requires_continuation"", ""token"": ""t2"", ""text"": ""B "", ""usage"": {""output"": 30}}},
      {""response"": {""id"": ""i3"", ""status"": ""completed"", ""text"": ""C""}}]";

    [TestMethod]
    public async Task UnaryTimeout_BoundsWholeCall_AllHopsFitSucceeds()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      var hopTokensCancelable = new List<bool>();
      server.OnRequest = (n, ct) =>
      {
        hopTokensCancelable.Add(ct.CanBeCanceled);
        _clock.Advance(10);  // each hop takes 10s
        return Task.CompletedTask;
      };

      CreateInteractionResponse response = await Create(server, Body(), timeout: TimeSpan.FromSeconds(60));

      Assert.AreEqual("completed", response.Interaction!.Status.Value);
      CollectionAssert.AreEqual(new[] { "i1", "i2", "i3" }, response.Interaction.ContinuationIds);
      Assert.AreEqual("A B C", response.Interaction.OutputText);
      Assert.AreEqual(3, server.RequestTokens.Count);
      // Each hop is sent with a cancellation token bounded by the time left on the call.
      CollectionAssert.AreEqual(new[] { true, true, true }, hopTokensCancelable);
    }

    [TestMethod]
    public async Task UnaryTimeout_ExpiryBetweenHopsThrowsInterruptedWithPartialResult()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) =>
      {
        _clock.Advance(10);
        return Task.CompletedTask;
      };

      var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
          () => Create(server, Body(), timeout: TimeSpan.FromSeconds(15)));

      // Hop 1 (10s) left 5s for hop 2, which used it up; hop 3 never started.
      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error.InnerException, typeof(ContinuationTimeoutException));
      Assert.IsInstanceOfType(error.InnerException, typeof(TimeoutException));
      Assert.AreEqual("t2", TokenName(error.ContinuationToken));
      Assert.AreEqual("i2", error.InteractionId);
      CollectionAssert.AreEqual(new[] { "i1", "i2" }, error.ContinuationIds.ToList());
      Assert.IsNotNull(error.PartialInteraction);
      Assert.AreEqual("requires_continuation", error.PartialInteraction!.Status.Value);
      Assert.AreEqual("t2", TokenName(error.PartialInteraction.ContinuationToken));
      Assert.AreEqual("A B ", error.PartialInteraction.OutputText);
      Assert.AreEqual(70, error.PartialInteraction.Usage!.TotalOutputTokens);
      CollectionAssert.AreEqual(new[] { "i1", "i2" }, error.PartialInteraction.ContinuationIds);
    }

    [TestMethod]
    public async Task UnaryTimeout_HopCancelledByDeadlineIsReportedAsTimeout()
    {
      // Real clock: the second hop hangs until the per-hop cancellation token (the time left on
      // the call) fires, which is reported as a timeout, not as a bare cancellation.
      InteractionsContinuation.MonotonicSeconds = _realClock;
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = async (n, ct) =>
      {
        if (n == 2)
        {
          await Task.Delay(TimeSpan.FromSeconds(10), ct);
        }
      };

      var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
          () => Create(server, Body(), timeout: TimeSpan.FromMilliseconds(300)));

      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error.InnerException, typeof(ContinuationTimeoutException));
      Assert.IsInstanceOfType(error.InnerException!.InnerException, typeof(OperationCanceledException));
      Assert.AreEqual("t1", TokenName(error.ContinuationToken));
      Assert.AreEqual("i1", error.InteractionId);
      Assert.AreEqual("A ", error.PartialInteraction!.OutputText);
    }

    [TestMethod]
    public async Task UnaryTimeout_FirstHopExpiryThrowsRawTimeout()
    {
      InteractionsContinuation.MonotonicSeconds = _realClock;
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) => n == 1 ? Task.Delay(TimeSpan.FromSeconds(10), ct) : Task.CompletedTask;

      // No hop completed, so there is nothing to resume: the timeout itself is thrown.
      await Assert.ThrowsExceptionAsync<ContinuationTimeoutException>(
          () => Create(server, Body(), timeout: TimeSpan.FromMilliseconds(200)));
      Assert.AreEqual(1, server.RequestTokens.Count);
    }

    [TestMethod]
    public async Task UnaryTimeout_IsPerRequestWhenAutomaticContinuationIsOff()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      var hopTokensCancelable = new List<bool>();
      server.OnRequest = (n, ct) =>
      {
        hopTokensCancelable.Add(ct.CanBeCanceled);
        _clock.Advance(1_000_000);  // far past any whole-call budget
        return Task.CompletedTask;
      };

      CreateInteractionResponse response = await Create(
          server, Body(), timeout: TimeSpan.FromSeconds(60), automaticContinuation: false);

      // One request, sent with the timeout, returned as-is although the (fake) clock ran out.
      Assert.AreEqual(1, server.RequestTokens.Count);
      CollectionAssert.AreEqual(new[] { true }, hopTokensCancelable);
      Assert.AreEqual("requires_continuation", response.Interaction!.Status.Value);
      Assert.AreEqual("t1", TokenName(response.Interaction.ContinuationToken));
      Assert.IsNull(response.Interaction.ContinuationIds);
    }

    [TestMethod]
    public async Task Unary_UserCancellationPropagatesUnwrapped()
    {
      using var cts = new CancellationTokenSource();
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) =>
      {
        if (n == 2)
        {
          cts.Cancel();
          ct.ThrowIfCancellationRequested();
        }
        return Task.CompletedTask;
      };

      Exception? error = null;
      try
      {
        await Create(server, Body(), timeout: TimeSpan.FromSeconds(60), cancellationToken: cts.Token);
      }
      catch (Exception e)
      {
        error = e;
      }
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
      Assert.AreEqual(2, server.RequestTokens.Count);
    }

    #endregion

    #region SDK timeout with automatic continuation

    // The Gaos client's own timeout bounds each request; CreateInteractionOptions.Timeout stays the
    // budget for the whole call and is not applied to each hop.
    private static Task<CreateInteractionResponse> CreateWithSdkTimeout(
        InteractionsContinuationTestSupport.FakeServer server,
        TimeSpan sdkTimeout,
        TimeSpan? timeout,
        CancellationToken cancellationToken = default)
    {
      var gaos = new Google.GenAI.Interactions.GenAI(
          security: new Google.GenAI.Interactions.Models.Components.Security { ApiKey = "test-key" },
          serverUrl: "https://example.test",
          client: new GaosHttpClient(new System.Net.Http.HttpClient(server)),
          timeout: sdkTimeout);
      return gaos.Interactions.CreateAsync(
          Body(),
          options: new CreateInteractionOptions
          {
            RetryConfig = InteractionsContinuationTestSupport.NoRetries,
            Timeout = timeout,
          },
          cancellationToken: cancellationToken);
    }

    [TestMethod]
    public async Task SdkTimeout_BoundsEachHopWithinALongerCallBudget()
    {
      InteractionsContinuation.MonotonicSeconds = _realClock;
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) => n == 2 ? Task.Delay(TimeSpan.FromSeconds(10), ct) : Task.CompletedTask;

      var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
          () => CreateWithSdkTimeout(server, TimeSpan.FromMilliseconds(300), timeout: TimeSpan.FromSeconds(60)));

      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error.InnerException, typeof(TaskCanceledException), $"got {error.InnerException}");
      Assert.IsInstanceOfType(error.InnerException!.InnerException, typeof(TimeoutException));
      Assert.IsNotInstanceOfType(error.InnerException.InnerException, typeof(ContinuationTimeoutException));
      Assert.AreEqual("t1", TokenName(error.ContinuationToken));
      Assert.AreEqual("A ", error.PartialInteraction!.OutputText);
    }

    [TestMethod]
    public async Task CallBudget_ShorterThanSdkTimeoutIsReportedAsContinuationTimeout()
    {
      InteractionsContinuation.MonotonicSeconds = _realClock;
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) => n == 2 ? Task.Delay(TimeSpan.FromSeconds(10), ct) : Task.CompletedTask;

      var error = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
          () => CreateWithSdkTimeout(server, TimeSpan.FromSeconds(60), timeout: TimeSpan.FromMilliseconds(300)));

      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error.InnerException, typeof(ContinuationTimeoutException), $"got {error.InnerException}");
      Assert.AreEqual("t1", TokenName(error.ContinuationToken));
    }

    [TestMethod]
    public async Task InfiniteCallBudget_KeepsTheSdkTimeoutPerHop()
    {
      InteractionsContinuation.MonotonicSeconds = _realClock;
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) => n == 1 ? Task.Delay(TimeSpan.FromSeconds(10), ct) : Task.CompletedTask;

      var error = await Assert.ThrowsExceptionAsync<TaskCanceledException>(
          () => CreateWithSdkTimeout(server, TimeSpan.FromMilliseconds(300), timeout: Timeout.InfiniteTimeSpan));

      Assert.AreEqual(1, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error.InnerException, typeof(TimeoutException));
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-1L)]
    [DataRow(-20_000_000L)]
    [DataRow((long)int.MaxValue * TimeSpan.TicksPerMillisecond + TimeSpan.TicksPerMillisecond)]
    public async Task CallBudget_OutOfRangeIsRejectedBeforeAnyRequest(long ticks)
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);

      var error = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
          () => Create(server, Body(), timeout: TimeSpan.FromTicks(ticks)));

      Assert.AreEqual("options", error.ParamName);
      Assert.AreEqual(TimeSpan.FromTicks(ticks), error.ActualValue);
      Assert.AreEqual(0, server.RequestTokens.Count);
    }

    [TestMethod]
    public async Task CallBudget_OutOfRangeIsRejectedWithoutAutomaticContinuation()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);

      await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
          () => Create(server, Body(), timeout: TimeSpan.Zero, automaticContinuation: false));

      Assert.AreEqual(0, server.RequestTokens.Count);
    }

    [TestMethod]
    public async Task SdkTimeout_UserCancellationAfterCheckpointPropagatesUnwrapped()
    {
      using var cts = new CancellationTokenSource();
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      server.OnRequest = (n, ct) =>
      {
        if (n == 2)
        {
          cts.Cancel();
          ct.ThrowIfCancellationRequested();
        }
        return Task.CompletedTask;
      };

      Exception? error = null;
      try
      {
        await CreateWithSdkTimeout(
            server, TimeSpan.FromSeconds(60), timeout: TimeSpan.FromSeconds(60), cancellationToken: cts.Token);
      }
      catch (Exception e)
      {
        error = e;
      }
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
      Assert.IsNotInstanceOfType(error!.InnerException, typeof(TimeoutException));
      Assert.AreEqual(cts.Token, ((OperationCanceledException)error).CancellationToken);
      Assert.AreEqual(2, server.RequestTokens.Count);
    }

    #endregion

    #region Stream timeout

    [TestMethod]
    public async Task StreamTimeout_ExpiryBetweenHopsThrowsInterrupted()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""s1""}, {""text"": ""Part 1 ""},
                      {""completed"": {""id"": ""s1"", ""status"": ""requires_continuation"", ""token"": ""ts1""}}]},
        {""events"": [{""created"": ""s2""}, {""completed"": {""id"": ""s2"", ""status"": ""completed""}}]}]");
      server.BeforeEvent = (request, index) =>
      {
        if (request == 1 && index == 2)
        {
          _clock.Advance(20);  // hop 1 outlives the 15s budget while sending its last event
        }
      };

      CreateInteractionResponse response = await Create(server, Body(stream: true), timeout: TimeSpan.FromSeconds(15));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      // Hop 1's events were all yielded; hop 2 never started.
      CollectionAssert.AreEqual(
          new[] { "interaction.created", "step.delta", "interaction.completed" },
          events.Select(e => e.Data.Type.Value).ToList());
      Assert.AreEqual(1, server.RequestTokens.Count);
      var interrupted = error as ContinuationInterruptedException;
      Assert.IsNotNull(interrupted, $"got {error}");
      Assert.IsInstanceOfType(interrupted!.InnerException, typeof(ContinuationTimeoutException));
      Assert.AreEqual("ts1", TokenName(interrupted.ContinuationToken));
      Assert.AreEqual("s1", interrupted.InteractionId);
      Assert.IsNull(interrupted.PartialInteraction);
      CollectionAssert.AreEqual(new[] { "s1" }, interrupted.ContinuationIds.ToList());
    }

    [TestMethod]
    public async Task StreamTimeout_ExpiryMidHopThrowsInterruptedWithLastCheckpoint()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""m1""}, {""text"": ""Part 1 ""},
                      {""completed"": {""id"": ""m1"", ""status"": ""requires_continuation"", ""token"": ""tm1""}}]},
        {""events"": [{""created"": ""m2""}, {""text"": ""Part 2a ""}, {""text"": ""Part 2b ""},
                      {""completed"": {""id"": ""m2"", ""status"": ""completed""}}]}]");
      server.BeforeEvent = (request, index) =>
      {
        if (request == 2 && index == 2)
        {
          _clock.Advance(100);  // the deadline passes while waiting for the next event
        }
      };

      CreateInteractionResponse response = await Create(server, Body(stream: true), timeout: TimeSpan.FromSeconds(60));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      // The event that arrived as the deadline passed is still delivered; the stream stops before
      // waiting for the next one.
      CollectionAssert.AreEqual(
          new[] { "interaction.created", "step.delta", "interaction.completed",
                  "interaction.created", "step.delta", "step.delta" },
          events.Select(e => e.Data.Type.Value).ToList());
      Assert.AreEqual(2, server.RequestTokens.Count);
      var interrupted = error as ContinuationInterruptedException;
      Assert.IsNotNull(interrupted, $"got {error}");
      Assert.IsInstanceOfType(interrupted!.InnerException, typeof(ContinuationTimeoutException));
      // Hop 2 produced output after hop 1's token, so resuming from tm1 re-generates "Part 2a ".
      Assert.AreEqual("tm1", TokenName(interrupted.ContinuationToken));
      Assert.AreEqual("m1", interrupted.InteractionId);
      CollectionAssert.AreEqual(new[] { "m1", "m2" }, interrupted.ContinuationIds.ToList());
    }

    [TestMethod]
    public async Task Stream_UserCancellationPropagatesUnwrapped()
    {
      using var cts = new CancellationTokenSource();
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""c1""}, {""text"": ""A""},
                      {""completed"": {""id"": ""c1"", ""status"": ""requires_continuation"", ""token"": ""tc1""}}]},
        {""events"": [{""created"": ""c2""}, {""completed"": {""id"": ""c2"", ""status"": ""completed""}}]}]");
      server.OnRequest = (n, ct) =>
      {
        if (n == 2)
        {
          cts.Cancel();
          ct.ThrowIfCancellationRequested();
        }
        return Task.CompletedTask;
      };

      CreateInteractionResponse response = await Create(
          server, Body(stream: true), timeout: TimeSpan.FromSeconds(60), cancellationToken: cts.Token);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.AreEqual(3, events.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
      Assert.AreEqual(cts.Token, ((OperationCanceledException)error!).CancellationToken);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Stream_UserCancellationMidHopKeepsTheCallerToken(bool alsoCancelEnumeration)
    {
      using var cts = new CancellationTokenSource();
      using var enumeratorCts = new CancellationTokenSource();
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""h1""}, {""text"": ""A""}, {""text"": ""B""},
                      {""completed"": {""id"": ""h1"", ""status"": ""completed""}}]}]");
      server.BeforeEvent = (request, index) =>
      {
        if (index == 2)
        {
          cts.Cancel();
          if (alsoCancelEnumeration)
          {
            enumeratorCts.Cancel();
          }
        }
      };

      CreateInteractionResponse response = await Create(
          server, Body(stream: true), timeout: TimeSpan.FromSeconds(60), cancellationToken: cts.Token);
      var events = new List<InteractionSSEStreamEvent>();
      Exception? error = null;
      try
      {
        await foreach (InteractionSSEStreamEvent ev in
                       response.InteractionSSEStreamEvent!.WithCancellation(
                           alsoCancelEnumeration ? enumeratorCts.Token : default))
        {
          events.Add(ev);
        }
      }
      catch (Exception e)
      {
        error = e;
      }

      Assert.AreEqual(2, events.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
      Assert.AreEqual(cts.Token, ((OperationCanceledException)error!).CancellationToken);
    }

    [TestMethod]
    public async Task Stream_EnumeratorCancellationMidHopKeepsTheEnumeratorToken()
    {
      using var cts = new CancellationTokenSource();
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""h1""}, {""text"": ""A""}, {""text"": ""B""},
                      {""completed"": {""id"": ""h1"", ""status"": ""completed""}}]}]");
      server.BeforeEvent = (request, index) =>
      {
        if (index == 2)
        {
          cts.Cancel();
        }
      };

      CreateInteractionResponse response = await Create(
          server, Body(stream: true), timeout: TimeSpan.FromSeconds(60));
      var events = new List<InteractionSSEStreamEvent>();
      var error = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
      {
        await foreach (InteractionSSEStreamEvent ev in response.InteractionSSEStreamEvent!.WithCancellation(cts.Token))
        {
          events.Add(ev);
        }
      });

      Assert.AreEqual(2, events.Count);
      Assert.AreEqual(cts.Token, error.CancellationToken);
    }

    [TestMethod]
    [DataRow("enumerator", "send")]
    [DataRow("enumerator", "read")]
    [DataRow("call", "send")]
    [DataRow("call", "read")]
    [DataRow("both", "send")]
    [DataRow("both", "read")]
    public async Task Stream_CancellationOnALaterHopKeepsTheCancelledToken(string cancelled, string phase)
    {
      using var callCts = new CancellationTokenSource();
      using var enumeratorCts = new CancellationTokenSource();
      CancellationTokenSource target = cancelled == "enumerator" ? enumeratorCts : callCts;
      Action cancel = () =>
      {
        target.Cancel();
        if (cancelled == "both")
        {
          enumeratorCts.Cancel();
        }
      };
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""l1""}, {""text"": ""A""},
                      {""completed"": {""id"": ""l1"", ""status"": ""requires_continuation"", ""token"": ""tl1""}}]},
        {""events"": [{""created"": ""l2""}, {""text"": ""B""}, {""text"": ""C""},
                      {""completed"": {""id"": ""l2"", ""status"": ""completed""}}]}]");
      if (phase == "send")
      {
        server.OnRequest = (n, ct) =>
        {
          if (n == 2)
          {
            cancel();
            ct.ThrowIfCancellationRequested();
          }
          return Task.CompletedTask;
        };
      }
      else
      {
        server.BeforeEvent = (request, index) =>
        {
          if (request == 2 && index == 2)
          {
            cancel();
          }
        };
      }

      CreateInteractionResponse response = await Create(
          server, Body(stream: true), timeout: TimeSpan.FromSeconds(60), cancellationToken: callCts.Token);
      var events = new List<InteractionSSEStreamEvent>();
      var error = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
      {
        await foreach (InteractionSSEStreamEvent ev in
                       response.InteractionSSEStreamEvent!.WithCancellation(enumeratorCts.Token))
        {
          events.Add(ev);
        }
      });

      Assert.AreEqual(phase == "send" ? 3 : 5, events.Count);
      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.AreEqual(target.Token, error.CancellationToken);
    }

    #endregion

    #region Stream cancellation

    private static string CreatedEvent(string id) =>
        $"{{\"event_type\":\"interaction.created\",\"interaction\":{{\"id\":\"{id}\",\"status\":\"in_progress\"}}}}";

    private static string TextEvent(string text) =>
        $"{{\"event_type\":\"step.delta\",\"index\":0,\"delta\":{{\"type\":\"text\",\"text\":\"{text}\"}}}}";

    private static string CheckpointEvent(string id, string token) =>
        $"{{\"event_type\":\"interaction.status_update\",\"interaction_id\":\"{id}\",\"status\":\"in_progress\"," +
        $"\"continuation_token\":\"{Token(token)}\"}}";

    private static string CompletedEvent(string id, string status, string? token = null) =>
        $"{{\"event_type\":\"interaction.completed\",\"interaction\":{{\"id\":\"{id}\",\"status\":\"{status}\"" +
        (token == null ? "" : $",\"continuation_token\":\"{Token(token)}\"") + "}}";

    /// <summary>
    /// Stands in for the single-hop sender: hop n streams <c>hops[n - 1]</c> through a reader bound
    /// to the hop's cancellation token, as the generated SSE reader is, and records each hop token.
    /// </summary>
    private sealed class StreamHopSender
    {
      private readonly string[][] _hops;

      public StreamHopSender(params string[][] hops)
      {
        _hops = hops;
      }

      public List<CancellationToken> HopTokens { get; } = new();

      /// <summary>The hop (1-based) whose request hangs until its token is cancelled.</summary>
      public int? StalledRequest { get; set; }

      /// <summary>The hop (1-based) whose stream hangs after its events until cancelled.</summary>
      public int? StalledStream { get; set; }

      /// <summary>The hop (1-based) whose stream fails after its events.</summary>
      public int? FailedStream { get; set; }

      /// <summary>
      /// Whether the reader checks its hop token before every event: a token source disposed while
      /// its hop is still read then fails the enumeration with ObjectDisposedException.
      /// </summary>
      public bool CheckHopTokens { get; set; }

      /// <summary>
      /// Whether the reader delivers its events whatever the state of its token, so only the
      /// stalled read that follows them can observe a cancellation.
      /// </summary>
      public bool EventsIgnoreCancellation { get; set; }

      /// <summary>How many reads stalled waiting for an event that never comes.</summary>
      public int StalledReads { get; private set; }

      public Action<int>? OnRequest { get; set; }

      /// <summary>How many times each hop's stream enumerator was disposed, by hop (1-based).</summary>
      public Dictionary<int, int> StreamDisposals { get; } = new();

      /// <summary>How many times each started hop's reader ran its cleanup, by hop (1-based).</summary>
      public Dictionary<int, int> StreamReleases { get; } = new();

      /// <summary>When set, the first hop's reader waits for it before its first event.</summary>
      public Task? FirstReadGate { get; set; }

      /// <summary>When set, disposing the first hop's stream waits for it before releasing the reader.</summary>
      public Task? FirstDisposeGate { get; set; }

      public async Task<CreateInteractionResponse> SendOnce(
          CreateInteractionRequest request,
          Google.GenAI.Interactions.Utils.Retries.RetryConfig? retryConfig,
          CancellationToken cancellationToken)
      {
        HopTokens.Add(cancellationToken);
        int hop = HopTokens.Count;
        OnRequest?.Invoke(hop);
        if (hop == StalledRequest)
        {
          await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        StreamDisposals[hop] = 0;
        return new CreateInteractionResponse
        {
          InteractionSSEStreamEvent = new CountedStream(
              Read(hop, _hops[hop - 1], hop == StalledStream, hop == FailedStream,
                   CheckHopTokens ? cancellationToken : (CancellationToken?)null, cancellationToken),
              () => StreamDisposals[hop]++,
              hop == 1 ? FirstDisposeGate : null),
        };
      }

      private async IAsyncEnumerable<InteractionSSEStreamEvent> Read(
          int hop, string[] events, bool stall, bool fail, CancellationToken? hopToken,
          [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
      {
        try
        {
          if (hop == 1 && FirstReadGate != null)
          {
            await FirstReadGate;
          }
          foreach (string e in events)
          {
            _ = hopToken?.WaitHandle;
            if (!EventsIgnoreCancellation)
            {
              cancellationToken.ThrowIfCancellationRequested();
              await Task.Yield();
            }
            yield return Event(e);
          }
          if (fail)
          {
            throw new InvalidOperationException("stream failed");
          }
          if (stall)
          {
            StalledReads++;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
          }
        }
        finally
        {
          StreamReleases[hop] = StreamReleases.TryGetValue(hop, out int released) ? released + 1 : 1;
        }
      }
    }

    private sealed class CountedStream : IAsyncEnumerable<InteractionSSEStreamEvent>
    {
      private readonly IAsyncEnumerable<InteractionSSEStreamEvent> _inner;
      private readonly Action _onDispose;
      private readonly Task? _disposeGate;

      public CountedStream(IAsyncEnumerable<InteractionSSEStreamEvent> inner, Action onDispose, Task? disposeGate)
      {
        _inner = inner;
        _onDispose = onDispose;
        _disposeGate = disposeGate;
      }

      public IAsyncEnumerator<InteractionSSEStreamEvent> GetAsyncEnumerator(
          CancellationToken cancellationToken = default) =>
          new Enumerator(_inner.GetAsyncEnumerator(cancellationToken), _onDispose, _disposeGate);

      private sealed class Enumerator : IAsyncEnumerator<InteractionSSEStreamEvent>
      {
        private readonly IAsyncEnumerator<InteractionSSEStreamEvent> _inner;
        private readonly Action _onDispose;
        private readonly Task? _disposeGate;

        public Enumerator(IAsyncEnumerator<InteractionSSEStreamEvent> inner, Action onDispose, Task? disposeGate)
        {
          _inner = inner;
          _onDispose = onDispose;
          _disposeGate = disposeGate;
        }

        public InteractionSSEStreamEvent Current => _inner.Current;

        public ValueTask<bool> MoveNextAsync() => _inner.MoveNextAsync();

        public async ValueTask DisposeAsync()
        {
          _onDispose();
          if (_disposeGate != null)
          {
            await _disposeGate;
          }
          await _inner.DisposeAsync();
        }
      }
    }

    private static Task<CreateInteractionResponse> CreateWith(
        StreamHopSender sender,
        TimeSpan? timeout,
        CancellationToken cancellationToken = default,
        bool? automaticContinuation = null) =>
        InteractionsContinuation.CreateAsync(
            sender.SendOnce, Body(stream: true), apiVersion: null,
            InteractionsContinuationTestSupport.NoRetries, cancellationToken, automaticContinuation, timeout);

    private static async Task<(List<InteractionSSEStreamEvent> Events, Exception? Error)> DrainWithin(
        IAsyncEnumerable<InteractionSSEStreamEvent> stream,
        CancellationToken enumeratorToken = default,
        Action<int>? afterEvent = null)
    {
      var events = new List<InteractionSSEStreamEvent>();
      async Task<Exception?> Run()
      {
        try
        {
          await foreach (InteractionSSEStreamEvent ev in stream.WithCancellation(enumeratorToken))
          {
            events.Add(ev);
            afterEvent?.Invoke(events.Count);
          }
          return null;
        }
        catch (Exception e)
        {
          return e;
        }
      }
      Task<Exception?> run = Run();
      if (await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10))) != run)
      {
        Assert.Fail($"The stream did not end within 10s after {events.Count} events.");
      }
      return (events, await run);
    }

    private static async Task<T> Within<T>(Task<T> task, string what)
    {
      await Within((Task)task, what);
      return await task;
    }

    private static async Task Within(Task task, string what)
    {
      if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10))) != task)
      {
        Assert.Fail($"{what} did not complete within 10s.");
      }
      await task;
    }

    private static void AssertDisposed(CancellationToken token, string what) =>
        Assert.ThrowsException<ObjectDisposedException>(() => token.WaitHandle, $"{what} was not disposed");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Stream_CallerCancellationInterruptsStalledRead(bool withTimeout)
    {
      using var cts = new CancellationTokenSource();
      var sender = new StreamHopSender(new[] { CreatedEvent("r1"), TextEvent("A") }) { StalledStream = 1 };

      CreateInteractionResponse response = await CreateWith(
          sender, withTimeout ? TimeSpan.FromSeconds(60) : null, cts.Token);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await DrainWithin(
          response.InteractionSSEStreamEvent!, afterEvent: count =>
          {
            if (count == 2)
            {
              cts.CancelAfter(TimeSpan.FromMilliseconds(50));
            }
          });

      Assert.AreEqual(2, events.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.AreEqual(1, sender.HopTokens.Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Stream_EnumeratorCancellationInterruptsStalledRead(bool withTimeout)
    {
      using var cts = new CancellationTokenSource();
      var sender = new StreamHopSender(new[] { CreatedEvent("e1"), TextEvent("A") }) { StalledStream = 1 };

      CreateInteractionResponse response = await CreateWith(sender, withTimeout ? TimeSpan.FromSeconds(60) : null);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await DrainWithin(
          response.InteractionSSEStreamEvent!, cts.Token, count =>
          {
            if (count == 2)
            {
              cts.CancelAfter(TimeSpan.FromMilliseconds(50));
            }
          });

      Assert.AreEqual(2, events.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Stream_EnumeratorCancellationInterruptsInFlightHop(bool withTimeout)
    {
      using var cts = new CancellationTokenSource();
      var sender = new StreamHopSender(
          new[] { CreatedEvent("h1"), TextEvent("A"), CompletedEvent("h1", "requires_continuation", "th1") },
          new[] { CreatedEvent("h2"), CompletedEvent("h2", "completed") })
      {
        StalledRequest = 2,
        OnRequest = hop =>
        {
          if (hop == 2)
          {
            cts.CancelAfter(TimeSpan.FromMilliseconds(50));
          }
        },
      };

      CreateInteractionResponse response = await CreateWith(sender, withTimeout ? TimeSpan.FromSeconds(60) : null);
      (List<InteractionSSEStreamEvent> events, Exception? error) =
          await DrainWithin(response.InteractionSSEStreamEvent!, cts.Token);

      Assert.AreEqual(3, events.Count);
      Assert.AreEqual(2, sender.HopTokens.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task StreamTimeout_BoundsStalledRead(bool afterCheckpoint)
    {
      // The fake clock never reaches the deadline, so only the hop timeout firing during the
      // stalled read can end the stream.
      string[] events = afterCheckpoint
          ? new[] { CreatedEvent("d1"), CheckpointEvent("d1", "td1") }
          : new[] { CreatedEvent("d1") };
      var sender = new StreamHopSender(events) { StalledStream = 1, EventsIgnoreCancellation = true };

      CreateInteractionResponse response = await CreateWith(sender, TimeSpan.FromMilliseconds(300));
      (List<InteractionSSEStreamEvent> received, Exception? error) = await DrainWithin(response.InteractionSSEStreamEvent!);

      // Reported as a timeout, never retried as a dropped connection.
      Assert.AreEqual(events.Length, received.Count);
      Assert.AreEqual(1, sender.StalledReads);
      Assert.AreEqual(1, sender.HopTokens.Count);
      Exception? timeout = error;
      if (afterCheckpoint)
      {
        var interrupted = error as ContinuationInterruptedException;
        Assert.IsNotNull(interrupted, $"got {error}");
        Assert.AreEqual("td1", TokenName(interrupted!.ContinuationToken));
        Assert.AreEqual("d1", interrupted.InteractionId);
        timeout = interrupted.InnerException;
      }
      Assert.IsInstanceOfType(timeout, typeof(ContinuationTimeoutException), $"got {error}");
      Assert.IsInstanceOfType(timeout!.InnerException, typeof(OperationCanceledException));
    }

    [TestMethod]
    public async Task StreamTimeout_BoundsStalledReadWithoutAutomaticContinuation()
    {
      var sender = new StreamHopSender(new[] { CreatedEvent("o1") })
      {
        StalledStream = 1,
        EventsIgnoreCancellation = true,
      };

      CreateInteractionResponse response = await CreateWith(
          sender, TimeSpan.FromMilliseconds(300), automaticContinuation: false);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await DrainWithin(response.InteractionSSEStreamEvent!);

      Assert.AreEqual(1, events.Count);
      Assert.AreEqual(1, sender.StalledReads);
      Assert.IsInstanceOfType(error, typeof(ContinuationTimeoutException), $"got {error}");
      Assert.IsInstanceOfType(error!.InnerException, typeof(OperationCanceledException));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Stream_EnumerationDisposedBeforeFirstMoveDisposesHopTokenSource(bool automaticContinuation)
    {
      var sender = new StreamHopSender(new[] { CreatedEvent("n1") });

      CreateInteractionResponse response = await CreateWith(
          sender, TimeSpan.FromSeconds(60), automaticContinuation: automaticContinuation);
      IAsyncEnumerator<InteractionSSEStreamEvent> enumerator =
          response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      await enumerator.DisposeAsync();

      Assert.AreEqual(1, sender.HopTokens.Count);
      AssertDisposed(sender.HopTokens[0], "the first hop's token source");
    }

    [TestMethod]
    [DataRow("complete", true)]
    [DataRow("break", true)]
    [DataRow("error", true)]
    [DataRow("cancel", true)]
    [DataRow("complete", false)]
    [DataRow("cancel", false)]
    public async Task Stream_HopTokenSourcesLiveUntilEnumerationEnds(string ending, bool withTimeout)
    {
      using var callerCts = new CancellationTokenSource();
      using var enumeratorCts = new CancellationTokenSource();
      var sender = new StreamHopSender(
          new[] { CreatedEvent("k1"), TextEvent("A"), CompletedEvent("k1", "requires_continuation", "tk1") },
          new[] { CreatedEvent("k2"), TextEvent("B"), CompletedEvent("k2", "completed") })
      {
        FailedStream = ending == "error" ? 2 : null,
        CheckHopTokens = true,
      };

      CreateInteractionResponse response = await CreateWith(
          sender, withTimeout ? TimeSpan.FromSeconds(60) : null, callerCts.Token);
      var events = new List<InteractionSSEStreamEvent>();
      Exception? error = null;
      try
      {
        await foreach (InteractionSSEStreamEvent ev in
                       response.InteractionSSEStreamEvent!.WithCancellation(enumeratorCts.Token))
        {
          events.Add(ev);
          if (events.Count == 4)
          {
            if (ending == "break")
            {
              break;
            }
            if (ending == "cancel")
            {
              callerCts.Cancel();
            }
          }
        }
      }
      catch (Exception e)
      {
        error = e;
      }

      switch (ending)
      {
        case "complete":
          Assert.IsNull(error, $"got {error}");
          Assert.AreEqual(6, events.Count);
          break;
        case "break":
          Assert.IsNull(error, $"got {error}");
          Assert.AreEqual(4, events.Count);
          break;
        case "error":
          Assert.IsInstanceOfType(error, typeof(InvalidOperationException), $"got {error}");
          Assert.AreEqual("stream failed", error!.Message);
          break;
        case "cancel":
          Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
          Assert.AreEqual(4, events.Count);
          break;
      }
      Assert.AreEqual(2, sender.HopTokens.Count);
      for (int i = 0; i < sender.HopTokens.Count; i++)
      {
        CancellationToken hopToken = sender.HopTokens[i];
        if (hopToken == callerCts.Token)
        {
          // Without a timeout the first hop is sent with the caller's own token.
          Assert.IsFalse(withTimeout);
          Assert.AreEqual(0, i);
          continue;
        }
        Assert.AreNotEqual(enumeratorCts.Token, hopToken);
        AssertDisposed(hopToken, $"hop {i + 1}'s token source");
      }
    }

    [TestMethod]
    [DataRow("never started", true)]
    [DataRow("break", true)]
    [DataRow("complete", true)]
    [DataRow("never started", false)]
    [DataRow("break", false)]
    [DataRow("complete", false)]
    public async Task Stream_EachHopStreamDisposedOnce(string ending, bool withTimeout)
    {
      var sender = new StreamHopSender(
          new[] { CreatedEvent("d1"), TextEvent("A"), CompletedEvent("d1", "requires_continuation", "td1") },
          new[] { CreatedEvent("d2"), TextEvent("B"), CompletedEvent("d2", "completed") });

      CreateInteractionResponse response = await CreateWith(sender, withTimeout ? TimeSpan.FromSeconds(60) : null);
      IAsyncEnumerator<InteractionSSEStreamEvent> enumerator =
          response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      try
      {
        if (ending == "break")
        {
          Assert.IsTrue(await enumerator.MoveNextAsync());
        }
        else if (ending == "complete")
        {
          while (await enumerator.MoveNextAsync())
          {
          }
        }
      }
      finally
      {
        await enumerator.DisposeAsync();
      }

      Assert.AreEqual(ending == "complete" ? 2 : 1, sender.StreamDisposals.Count);
      foreach (KeyValuePair<int, int> hop in sender.StreamDisposals)
      {
        Assert.AreEqual(1, hop.Value, $"hop {hop.Key}'s stream disposals");
      }
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(false, false)]
    public async Task Stream_DisposalRejectedDuringPendingMoveReleasesFirstHopOnRetry(
        bool withTimeout, bool automaticContinuation)
    {
      var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      var sender = new StreamHopSender(new[] { CreatedEvent("g1"), TextEvent("A") }) { FirstReadGate = gate.Task };

      CreateInteractionResponse response = await CreateWith(
          sender, withTimeout ? TimeSpan.FromSeconds(60) : null, automaticContinuation: automaticContinuation);
      IAsyncEnumerator<InteractionSSEStreamEvent> enumerator =
          response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      ValueTask<bool> move = enumerator.MoveNextAsync();
      Assert.IsFalse(move.IsCompleted);

      await Assert.ThrowsExceptionAsync<NotSupportedException>(async () => await enumerator.DisposeAsync());
      gate.SetResult(true);
      Assert.IsTrue(await move);
      await enumerator.DisposeAsync();

      Assert.AreEqual(1, sender.StreamReleases.GetValueOrDefault(1), "the first hop's reader releases");
      Assert.AreEqual(1, sender.StreamDisposals.Count);
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(false, false)]
    public async Task Stream_MoveRejectedDuringPendingDisposalAndFirstHopReleasedOnce(
        bool withTimeout, bool automaticContinuation)
    {
      var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      var sender = new StreamHopSender(new[] { CreatedEvent("p1"), TextEvent("A") }) { FirstDisposeGate = gate.Task };

      CreateInteractionResponse response = await CreateWith(
          sender, withTimeout ? TimeSpan.FromSeconds(60) : null, automaticContinuation: automaticContinuation);
      IAsyncEnumerator<InteractionSSEStreamEvent> enumerator =
          response.InteractionSSEStreamEvent!.GetAsyncEnumerator();
      Assert.IsTrue(await enumerator.MoveNextAsync());
      ValueTask dispose = enumerator.DisposeAsync();
      try
      {
        Assert.IsFalse(dispose.IsCompleted);
        Assert.AreEqual(1, sender.StreamDisposals[1], "disposal reached the first hop");

        // On its own thread: a move that is not rejected can block until the disposal completes.
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => Within(Task.Run(() => enumerator.MoveNextAsync().AsTask()), "the competing move"));
      }
      finally
      {
        gate.TrySetResult(true);
      }
      await Within(dispose.AsTask(), "the disposal");
      Assert.IsFalse(await Within(enumerator.MoveNextAsync().AsTask(), "a move after disposal"));
      await Within(enumerator.DisposeAsync().AsTask(), "a repeated disposal");

      Assert.AreEqual(1, sender.StreamReleases.GetValueOrDefault(1), "the first hop's reader releases");
      Assert.AreEqual(1, sender.StreamDisposals.Count);
      Assert.AreEqual(1, sender.StreamDisposals[1], "the first hop's stream disposals");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TimeoutBoundStream_SecondEnumerationYieldsNoEvents(bool automaticContinuation)
    {
      var sender = new StreamHopSender(new[] { CreatedEvent("s1"), CompletedEvent("s1", "completed") });

      CreateInteractionResponse response = await CreateWith(
          sender, TimeSpan.FromMinutes(1), automaticContinuation: automaticContinuation);
      var (first, firstError) = await DrainWithin(response.InteractionSSEStreamEvent!);
      var (second, secondError) = await DrainWithin(response.InteractionSSEStreamEvent!);

      Assert.IsNull(firstError, $"First enumeration failed: {firstError}");
      Assert.AreEqual(2, first.Count);
      Assert.IsNull(secondError, $"Second enumeration failed: {secondError}");
      Assert.AreEqual(0, second.Count);
      Assert.AreEqual(1, sender.HopTokens.Count);
      Assert.AreEqual(1, sender.StreamDisposals[1]);
    }

    #endregion

    #region Request shaping

    [TestMethod]
    public async Task Create_LeavesMaxOutputTokensUnsetAndPreservesGenerationConfigWithoutMutatingCaller()
    {
      // Default unary call without GenerationConfig leaves GenerationConfig and MaxOutputTokens unset.
      var defaultServer = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      CreateInteractionRequestBody defaultBody = Body();
      CreateInteractionResponse defaultResponse = await Create(defaultServer, defaultBody);

      Assert.AreEqual("completed", defaultResponse.Interaction!.Status.Value);
      Assert.IsNull(defaultBody.CreateModelInteraction!.GenerationConfig);
      CollectionAssert.AreEqual(new JsonNode?[] { null, null, null }, defaultServer.RequestGenerationConfigs);
      CollectionAssert.AreEqual(new int?[] { null, null, null }, defaultServer.RequestMaxOutputTokens);

      // Caller-provided GenerationConfig without MaxOutputTokens is preserved across hops without
      // injecting MaxOutputTokens or mutating the caller's request objects.
      var config = new GenerationConfig { Seed = 7 };
      var model = new CreateModelInteraction
      {
        Model = Model.Of("gemini-2.5-pro"),
        Input = "Hello",
        GenerationConfig = config,
      };
      CreateInteractionRequestBody configuredBody =
          CreateInteractionRequestBody.CreateCreateModelInteraction(model);
      var configuredServer = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);

      CreateInteractionResponse configuredResponse = await Create(configuredServer, configuredBody);

      Assert.AreEqual("completed", configuredResponse.Interaction!.Status.Value);
      CollectionAssert.AreEqual(new int?[] { null, null, null }, configuredServer.RequestMaxOutputTokens);
      Assert.AreEqual(3, configuredServer.RequestGenerationConfigs.Count);
      foreach (JsonNode? sentConfig in configuredServer.RequestGenerationConfigs)
      {
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("{\"seed\":7}"), sentConfig), $"got {sentConfig}");
      }
      Assert.IsNull(config.MaxOutputTokens, "the caller's GenerationConfig was mutated");
      Assert.AreEqual(7, config.Seed);
      Assert.AreSame(config, model.GenerationConfig);
      Assert.IsNull(model.ContinuationToken, "the caller's CreateModelInteraction was mutated");
      Assert.IsNull(model.PreviousInteractionId, "the caller's CreateModelInteraction was mutated");
      Assert.IsNotNull(model.Input, "the caller's CreateModelInteraction was mutated");

      // Explicit MaxOutputTokens is preserved as-is.
      config.MaxOutputTokens = 16000;
      ContinuationRequest prepared = ContinuationRequest.FromCreateArgs(configuredBody, automaticContinuation: null);
      Assert.AreSame(configuredBody, prepared.Body);
      Assert.AreEqual(16000, prepared.Body.CreateModelInteraction!.GenerationConfig!.MaxOutputTokens);
      Assert.AreEqual(7, prepared.Body.CreateModelInteraction.GenerationConfig.Seed);
    }

    [TestMethod]
    public void ContinuationBody_StoreTrueSendsOwnerAndOmitsInput_StoreFalseResendsInput()
    {
      var model = new CreateModelInteraction
      {
        Model = Model.Of("gemini-2.5-pro"),
        Input = "Hello",
        PreviousInteractionId = "turn0",
        SystemInstruction = "be brief",
      };
      CreateInteractionRequestBody body = CreateInteractionRequestBody.CreateCreateModelInteraction(model);

      CreateModelInteraction stored = InteractionsContinuation.ContinuationBody(body, "tok", "i1").CreateModelInteraction!;
      Assert.AreEqual("tok", stored.ContinuationToken);
      Assert.AreEqual("i1", stored.PreviousInteractionId);
      Assert.IsNull(stored.Input);
      Assert.AreEqual("be brief", stored.SystemInstruction);

      // Resuming from the caller's own token (no owner) resends the original request unchanged.
      CreateModelInteraction own = InteractionsContinuation.ContinuationBody(body, "tok", null).CreateModelInteraction!;
      Assert.AreEqual("tok", own.ContinuationToken);
      Assert.AreEqual("turn0", own.PreviousInteractionId);
      Assert.IsNotNull(own.Input);

      model.Store = false;
      CreateModelInteraction stateless = InteractionsContinuation.ContinuationBody(body, "tok", "i1").CreateModelInteraction!;
      Assert.AreEqual("tok", stateless.ContinuationToken);
      Assert.AreEqual("turn0", stateless.PreviousInteractionId);
      Assert.IsNotNull(stateless.Input);

      // The caller's body is untouched.
      Assert.IsNull(model.ContinuationToken);
      Assert.AreEqual("turn0", model.PreviousInteractionId);
      Assert.IsNotNull(model.Input);
    }

    [TestMethod]
    public void MergeUnaryHops_DoesNotMutateHopsAndSumsUsageByModality()
    {
      Interaction hop1 = DeserializeInteraction(@"{
        ""id"": ""i1"", ""status"": ""requires_continuation"", ""continuation_token"": ""dDE="", ""created"": ""c1"",
        ""previous_interaction_id"": ""turn0"",
        ""steps"": [{""type"": ""user_input"", ""content"": [{""type"": ""text"", ""text"": ""Hi""}]},
                    {""type"": ""model_output"", ""content"": [{""type"": ""text"", ""text"": ""A""}]}],
        ""usage"": {""total_input_tokens"": 10, ""total_output_tokens"": 5, ""total_tokens"": 15,
                    ""output_tokens_by_modality"": [{""modality"": ""text"", ""tokens"": 5}]}}");
      Interaction hop2 = DeserializeInteraction(@"{
        ""id"": ""i2"", ""status"": ""completed"", ""created"": ""c2"", ""previous_interaction_id"": ""i1"",
        ""steps"": [{""type"": ""user_input"", ""content"": [{""type"": ""text"", ""text"": ""Hi""}]},
                    {""type"": ""model_output"", ""content"": [{""type"": ""text"", ""text"": ""B""}]}],
        ""usage"": {""total_input_tokens"": 15, ""total_output_tokens"": 7, ""total_tokens"": 22,
                    ""output_tokens_by_modality"": [{""modality"": ""text"", ""tokens"": 6}, {""modality"": ""image"", ""tokens"": 1}]}}");

      Interaction merged = InteractionsContinuation.MergeUnaryHops(new[] { hop1, hop2 });

      Assert.AreEqual("i2", merged.Id);
      Assert.AreEqual("completed", merged.Status.Value);
      Assert.IsNull(merged.ContinuationToken);
      Assert.AreEqual("c1", merged.Created);
      Assert.AreEqual("turn0", merged.PreviousInteractionId);
      CollectionAssert.AreEqual(new[] { "user_input", "model_output", "model_output" },
                                merged.Steps!.Select(s => s.Type.Value).ToList());
      Assert.AreEqual("AB", merged.OutputText);
      CollectionAssert.AreEqual(new[] { "i1", "i2" }, merged.ContinuationIds);
      Assert.AreEqual(25, merged.Usage!.TotalInputTokens);
      Assert.AreEqual(12, merged.Usage.TotalOutputTokens);
      Assert.AreEqual(37, merged.Usage.TotalTokens);
      Assert.AreEqual(10, merged.Usage.InitialInputTokens);
      CollectionAssert.AreEqual(new[] { "text:11", "image:1" },
                                merged.Usage.OutputTokensByModality!.Select(m => $"{m.Modality!.Value}:{m.Tokens}").ToList());

      // The hops themselves are untouched.
      Assert.AreEqual(2, hop1.Steps!.Count);
      Assert.AreEqual(2, hop2.Steps!.Count);
      Assert.IsNull(hop2.ContinuationIds);
      Assert.AreEqual(7, hop2.Usage!.TotalOutputTokens);
      Assert.AreEqual(5, hop1.Usage!.OutputTokensByModality![0].Tokens);
      Assert.AreEqual("i1", hop2.PreviousInteractionId);
    }

    [TestMethod]
    public void MergeUsages_CoversEveryNullableTokenCount()
    {
      var summedProperties = new[]
      {
        nameof(Usage.TotalCachedTokens),
        nameof(Usage.TotalInputTokens),
        nameof(Usage.TotalOutputTokens),
        nameof(Usage.TotalThoughtTokens),
        nameof(Usage.TotalTokens),
        nameof(Usage.TotalToolUseTokens),
      };
      var tokenCounts = typeof(Usage).GetProperties()
          .Where(property => property.PropertyType == typeof(int?)
              && property.Name != nameof(Usage.InitialInputTokens))
          .ToArray();
      CollectionAssert.AreEquivalent(summedProperties, tokenCounts.Select(property => property.Name).ToArray());

      var first = new Usage { InitialInputTokens = 7 };
      var second = new Usage { InitialInputTokens = 8 };
      for (int i = 0; i < tokenCounts.Length; i++)
      {
        tokenCounts[i].SetValue(first, i + 1);
        tokenCounts[i].SetValue(second, (i + 1) * 10);
      }

      Usage? merged = InteractionsContinuation.MergeUsages(new[] { first, second });

      Assert.IsNotNull(merged);
      for (int i = 0; i < tokenCounts.Length; i++)
      {
        Assert.AreEqual((i + 1) * 11, tokenCounts[i].GetValue(merged), tokenCounts[i].Name);
      }
      Assert.AreEqual(7, merged.InitialInputTokens);
    }

    [TestMethod]
    public void MergeUsages_SumsModalityAndGroundingCountsAfterAHopWithoutThem()
    {
      static Usage HopUsage(int? tokens, int? count) => new Usage
      {
        OutputTokensByModality = new List<ModalityTokens> { new ModalityTokens { Modality = "text", Tokens = tokens } },
        GroundingToolCount = new List<GroundingToolCount> { new GroundingToolCount { Type = "google_search", Count = count } },
      };
      Usage first = HopUsage(tokens: null, count: null);
      Usage second = HopUsage(tokens: 6, count: 2);
      Usage third = HopUsage(tokens: 4, count: null);

      Usage? merged = InteractionsContinuation.MergeUsages(new[] { first, second, third });

      Assert.IsNotNull(merged);
      CollectionAssert.AreEqual(new[] { "text:10" },
                                merged.OutputTokensByModality!.Select(m => $"{m.Modality!.Value}:{m.Tokens}").ToList());
      CollectionAssert.AreEqual(new[] { "google_search:2" },
                                merged.GroundingToolCount!.Select(g => $"{g.Type!.Value}:{g.Count}").ToList());
      Assert.IsNull(first.OutputTokensByModality![0].Tokens);
      Assert.IsNull(first.GroundingToolCount![0].Count);
    }

    [TestMethod]
    public void MergeUnaryHops_InitialInputTokensUsesFirstHopWithoutLeakingLaterHops()
    {
      // Explicit initial_input_tokens on hop 1 takes precedence over total_input_tokens and hop 2.
      Interaction explicitFirst = DeserializeInteraction(@"{
        ""id"": ""i1"", ""status"": ""requires_continuation"", ""continuation_token"": ""dDE="",
        ""usage"": {""initial_input_tokens"": 8, ""total_input_tokens"": 10, ""total_output_tokens"": 5}}");
      Interaction secondWithInitial = DeserializeInteraction(@"{
        ""id"": ""i2"", ""status"": ""completed"",
        ""usage"": {""initial_input_tokens"": 20, ""total_input_tokens"": 25, ""total_output_tokens"": 7}}");

      Interaction mergedExplicit = InteractionsContinuation.MergeUnaryHops(
          new[] { explicitFirst, secondWithInitial });
      Assert.AreEqual(8, mergedExplicit.Usage!.InitialInputTokens);
      Assert.AreEqual(35, mergedExplicit.Usage.TotalInputTokens);
      Assert.AreEqual(12, mergedExplicit.Usage.TotalOutputTokens);

      // When hop 1 omits both initial_input_tokens and total_input_tokens, hop 2's value does not leak.
      Interaction firstWithoutInputTokens = DeserializeInteraction(@"{
        ""id"": ""i1"", ""status"": ""requires_continuation"", ""continuation_token"": ""dDE="",
        ""usage"": {""total_output_tokens"": 5}}");
      Interaction mergedMissingInput = InteractionsContinuation.MergeUnaryHops(
          new[] { firstWithoutInputTokens, secondWithInitial });
      Assert.IsNull(mergedMissingInput.Usage!.InitialInputTokens);
      Assert.AreEqual(25, mergedMissingInput.Usage.TotalInputTokens);
      Assert.AreEqual(12, mergedMissingInput.Usage.TotalOutputTokens);

      // Direct MergeUsages overload also clears later hops' InitialInputTokens when hop 1 lacks input counts.
      Usage directMerged = InteractionsContinuation.MergeUsages(
          new[] { firstWithoutInputTokens.Usage!, secondWithInitial.Usage! })!;
      Assert.IsNull(directMerged.InitialInputTokens);

      // When hop 1 omits usage altogether, hop 2's InitialInputTokens and TotalInputTokens do not leak.
      Interaction firstWithoutUsage = DeserializeInteraction(@"{
        ""id"": ""i1"", ""status"": ""requires_continuation"", ""continuation_token"": ""dDE=""}");
      Interaction mergedMissingUsage = InteractionsContinuation.MergeUnaryHops(
          new[] { firstWithoutUsage, secondWithInitial });
      Assert.IsNull(mergedMissingUsage.Usage!.InitialInputTokens);
      Assert.AreEqual(25, mergedMissingUsage.Usage.TotalInputTokens);
      Assert.AreEqual(7, mergedMissingUsage.Usage.TotalOutputTokens);
    }

    [TestMethod]
    public async Task Interrupted_StoreFalseLeavesInteractionIdNull()
    {
      var unaryServer = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""response"": {""id"": ""i1"", ""status"": ""requires_continuation"", ""token"": ""t1"", ""text"": ""A ""}},
        {""status"": 503}]");
      var unaryError = await Assert.ThrowsExceptionAsync<ContinuationInterruptedException>(
          () => Create(unaryServer, Body(configure: b => b.Store = false)));
      Assert.AreEqual("t1", TokenName(unaryError.ContinuationToken));
      Assert.IsNull(unaryError.InteractionId);
      CollectionAssert.AreEqual(new[] { "i1" }, unaryError.ContinuationIds.ToList());
      Assert.IsNotNull(unaryError.PartialInteraction);
      Assert.AreEqual("A ", unaryError.PartialInteraction!.OutputText);

      var streamServer = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""s1""}, {""text"": ""Part 1 ""},
                      {""completed"": {""id"": ""s1"", ""status"": ""requires_continuation"", ""token"": ""ts1""}}]},
        {""status"": 503}]");
      CreateInteractionResponse streamResponse =
          await Create(streamServer, Body(stream: true, configure: b => b.Store = false));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(streamResponse);
      Assert.AreEqual(3, events.Count);
      var streamError = error as ContinuationInterruptedException;
      Assert.IsNotNull(streamError, $"got {error}");
      Assert.AreEqual("ts1", TokenName(streamError!.ContinuationToken));
      Assert.IsNull(streamError.InteractionId);
      CollectionAssert.AreEqual(new[] { "s1" }, streamError.ContinuationIds.ToList());
      Assert.IsNull(streamError.PartialInteraction);
    }

    #endregion

    #region Opt-out warning

    [TestMethod]
    public async Task OptOut_WarnsOnceWhenStoppingAtRequiresContinuation()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      Assert.IsFalse(InteractionsContinuation.IncompleteContinuationWarnedForTesting);

      await Create(server, Body(), automaticContinuation: false);
      Assert.IsTrue(InteractionsContinuation.IncompleteContinuationWarnedForTesting);

      // A caller resuming with its own token is driving continuation manually: no warning.
      InteractionsContinuation.ResetIncompleteContinuationWarningForTesting();
      server = new InteractionsContinuationTestSupport.FakeServer(ThreeUnaryHops);
      await Create(server, Body(configure: b => b.ContinuationToken = Token("t0")), automaticContinuation: false);
      Assert.IsFalse(InteractionsContinuation.IncompleteContinuationWarnedForTesting);
    }

    [TestMethod]
    public async Task OptOut_StreamWarnsWhenLeftUncontinued()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""w1""}, {""text"": ""A""},
                      {""completed"": {""id"": ""w1"", ""status"": ""requires_continuation"", ""token"": ""tw1""}}]}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true), automaticContinuation: false);
      Assert.IsFalse(InteractionsContinuation.IncompleteContinuationWarnedForTesting);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.IsNull(error);
      Assert.AreEqual(3, events.Count);
      Assert.AreEqual(1, server.RequestTokens.Count);
      Assert.IsTrue(InteractionsContinuation.IncompleteContinuationWarnedForTesting);
    }

    [TestMethod]
    public async Task OptOut_StreamTruncatedEofThrowsEndOfStreamBeforeWarning()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""w2""}, {""text"": ""A""},
                      {""completed"": {""id"": ""w2"", ""status"": ""requires_continuation"", ""token"": ""tw2""}}],
         ""then"": ""eof_without_sentinel""}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true), automaticContinuation: false);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.AreEqual(3, events.Count);
      Assert.AreEqual(1, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error, typeof(EndOfStreamException), $"got {error}");
      Assert.IsFalse(InteractionsContinuation.IncompleteContinuationWarnedForTesting);
    }

    #endregion

    #region Truncated SSE (missing [DONE] sentinel)

    [TestMethod]
    public async Task Stream_TruncatedEofAfterCheckpointResumes()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""te1""}, {""checkpoint"": ""tte1""}],
         ""then"": ""eof_without_sentinel""},
        {""events"": [{""created"": ""te2""}, {""text"": ""B""},
                      {""completed"": {""id"": ""te2"", ""status"": ""completed""}}]}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.IsNull(error, $"unexpected error: {error}");
      Assert.AreEqual(5, events.Count);
      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.IsNull(server.RequestTokens[0]);
      Assert.AreEqual("tte1", server.RequestTokens[1]);
      Assert.AreEqual("te1", server.RequestPreviousIds[1]);
    }

    [TestMethod]
    public async Task Stream_TruncatedEofAfterContentPastCheckpointThrowsInterrupted()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""tc1""}, {""checkpoint"": ""ttc1""}, {""text"": ""A""}],
         ""then"": ""eof_without_sentinel""}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.AreEqual(3, events.Count);
      Assert.AreEqual(1, server.RequestTokens.Count);
      var interrupted = error as ContinuationInterruptedException;
      Assert.IsNotNull(interrupted, $"got {error}");
      Assert.IsInstanceOfType(interrupted!.InnerException, typeof(EndOfStreamException));
      Assert.AreEqual("ttc1", TokenName(interrupted.ContinuationToken));
      Assert.AreEqual("tc1", interrupted.InteractionId);
    }

    [TestMethod]
    public async Task Stream_TruncatedEofOnFirstHopBeforeCheckpointThrowsRawEndOfStream()
    {
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""tf1""}, {""text"": ""A""}],
         ""then"": ""eof_without_sentinel""}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.AreEqual(2, events.Count);
      Assert.AreEqual(1, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error, typeof(EndOfStreamException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
    }

    [TestMethod]
    public async Task Stream_TruncatedEofAfterRequiresContinuationWithTokenContinuesToNextHop()
    {
      // interaction.completed resets ContentSinceCheckpoint, so a hop that reaches
      // requires_continuation with a token resumes onto the next hop even if [DONE] is omitted.
      var server = new InteractionsContinuationTestSupport.FakeServer(@"[
        {""events"": [{""created"": ""tr1""}, {""text"": ""A""},
                      {""completed"": {""id"": ""tr1"", ""status"": ""requires_continuation"", ""token"": ""ttr1""}}],
         ""then"": ""eof_without_sentinel""},
        {""events"": [{""created"": ""tr2""}, {""text"": ""B""},
                      {""completed"": {""id"": ""tr2"", ""status"": ""completed""}}]}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.IsNull(error, $"unexpected error: {error}");
      Assert.AreEqual(6, events.Count);
      Assert.AreEqual(2, server.RequestTokens.Count);
      Assert.AreEqual("ttr1", server.RequestTokens[1]);
      Assert.AreEqual("tr1", server.RequestPreviousIds[1]);
    }

    [TestMethod]
    [DataRow("completed")]
    [DataRow("error")]
    [DataRow("requires_continuation_without_token")]
    public async Task Stream_TruncatedEofAfterTerminalEventThrowsEndOfStream(string terminalKind)
    {
      string terminalEvent = terminalKind switch
      {
        "completed" => @"{""completed"": {""id"": ""tt1"", ""status"": ""completed""}}",
        "error" => @"{""error"": 503}",
        "requires_continuation_without_token" =>
            @"{""completed"": {""id"": ""tt1"", ""status"": ""requires_continuation""}}",
        _ => throw new ArgumentOutOfRangeException(nameof(terminalKind)),
      };
      var server = new InteractionsContinuationTestSupport.FakeServer($@"[
        {{""events"": [{{""created"": ""tt1""}}, {{""text"": ""A""}}, {terminalEvent}],
          ""then"": ""eof_without_sentinel""}}]");

      CreateInteractionResponse response = await Create(server, Body(stream: true));
      (List<InteractionSSEStreamEvent> events, Exception? error) = await Drain(response);

      Assert.AreEqual(3, events.Count);
      Assert.AreEqual(1, server.RequestTokens.Count);
      Assert.IsInstanceOfType(error, typeof(EndOfStreamException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException);
    }

    #endregion

    #region Cancellation vs. timeout races and cancellation-induced IOException

    [TestMethod]
    [DataRow("send")]
    [DataRow("read_user")]
    [DataRow("read_enumerator")]
    public async Task Stream_CallerCancellationWinsRaceAgainstHopTimeout(string phase)
    {
      using var userCts = new CancellationTokenSource();
      using var enumCts = new CancellationTokenSource();
      int sendCount = 0;

      Task<CreateInteractionResponse> SendOnce(
          CreateInteractionRequest request,
          Google.GenAI.Interactions.Utils.Retries.RetryConfig? retryConfig,
          CancellationToken hopToken)
      {
        int hop = Interlocked.Increment(ref sendCount);
        if (phase == "send" && hop == 2)
        {
          return WaitForHopTimeoutThenCancelCallerAsync(hopToken, userCts);
        }
        IAsyncEnumerable<InteractionSSEStreamEvent> stream = hop == 1
            ? (phase == "send"
                ? YieldEvents(
                    CreatedEvent("rc1"),
                    TextEvent("A"),
                    CompletedEvent("rc1", "requires_continuation", "trc1"))
                : YieldThenWaitForHopTimeoutAndCancelAsync(
                    new[] { CreatedEvent("rc1"), CheckpointEvent("rc1", "trc1") },
                    hopToken,
                    phase == "read_user" ? userCts : enumCts))
            : YieldEvents(CreatedEvent("rc2"), CompletedEvent("rc2", "completed"));
        return Task.FromResult(new CreateInteractionResponse { InteractionSSEStreamEvent = stream });
      }

      // Deterministic race: the fake hop waits until the hop timeout token itself has fired,
      // then cancels the caller/enumerator token before throwing OperationCanceledException(hopToken).
      // Caller cancellation must still win over timeout classification.
      CreateInteractionResponse response = await InteractionsContinuation.CreateAsync(
          SendOnce, Body(stream: true), apiVersion: null,
          InteractionsContinuationTestSupport.NoRetries, userCts.Token,
          automaticContinuation: true, timeout: TimeSpan.FromMilliseconds(20));

      (List<InteractionSSEStreamEvent> events, Exception? error) = await DrainWithin(
          response.InteractionSSEStreamEvent!, enumCts.Token);

      Assert.AreEqual(phase == "send" ? 3 : 2, events.Count);
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationTimeoutException, $"caller cancellation misclassified as timeout: {error}");
      Assert.IsFalse(error is ContinuationInterruptedException, $"caller cancellation wrapped as interrupted: {error}");
    }

    private static async Task<CreateInteractionResponse> WaitForHopTimeoutThenCancelCallerAsync(
        CancellationToken hopToken, CancellationTokenSource callerCts)
    {
      var fired = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      using (hopToken.Register(() => fired.TrySetResult(true)))
      {
        await Within(fired.Task, "hop timeout firing during send");
      }
      callerCts.Cancel();
      throw new OperationCanceledException(hopToken);
    }

    private static async IAsyncEnumerable<InteractionSSEStreamEvent> YieldEvents(params string[] events)
    {
      foreach (string e in events)
      {
        await Task.Yield();
        yield return Event(e);
      }
    }

    private static async IAsyncEnumerable<InteractionSSEStreamEvent> YieldThenWaitForHopTimeoutAndCancelAsync(
        string[] events,
        CancellationToken hopToken,
        CancellationTokenSource callerCts,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      _ = cancellationToken;
      foreach (string e in events)
      {
        await Task.Yield();
        yield return Event(e);
      }
      var fired = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      using (hopToken.Register(() => fired.TrySetResult(true)))
      {
        await Within(fired.Task, "hop timeout firing during read");
      }
      callerCts.Cancel();
      throw new OperationCanceledException(hopToken);
    }

    [TestMethod]
    [DataRow("user", true)]
    [DataRow("user", false)]
    [DataRow("enumerator", true)]
    [DataRow("enumerator", false)]
    public async Task Stream_CancellationInducedIOExceptionPropagatesAsCancellation(string cancelWhich, bool withTimeout)
    {
      using var userCts = new CancellationTokenSource();
      using var enumCts = new CancellationTokenSource();
      CancellationTokenSource toCancel = cancelWhich == "user" ? userCts : enumCts;
      int requests = 0;

      string firstChunk =
          $"event: interaction.created\ndata: {CreatedEvent("io1")}\n\n" +
          $"event: interaction.status_update\ndata: {CheckpointEvent("io1", "tio1")}\n\n";

      var handler = new CancelWithIOExceptionHandler(() =>
      {
        requests++;
        var stream = new CancelThenThrowIOExceptionStream(
            Encoding.UTF8.GetBytes(firstChunk),
            () => toCancel.Cancel());
        var content = new StreamContent(stream);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
      });

      Client client = InteractionsContinuationTestSupport.MakeClient(handler);
      CreateInteractionResponse response = await client.Interactions.CreateAsync(
          Body(stream: true),
          options: new CreateInteractionOptions
          {
            RetryConfig = InteractionsContinuationTestSupport.NoRetries,
            Timeout = withTimeout ? TimeSpan.FromSeconds(60) : null,
          },
          cancellationToken: userCts.Token);
      (List<InteractionSSEStreamEvent> events, Exception? error) = await DrainWithin(
          response.InteractionSSEStreamEvent!, enumCts.Token);

      Assert.AreEqual(2, events.Count);
      Assert.AreEqual(1, requests, "cancelled read must not retry as a transport drop");
      Assert.IsInstanceOfType(error, typeof(OperationCanceledException), $"got {error}");
      Assert.IsFalse(error is ContinuationInterruptedException, $"got {error}");
      Assert.IsFalse(error is EndOfStreamException, $"got {error}");
    }

    private sealed class CancelWithIOExceptionHandler : HttpMessageHandler
    {
      private readonly Func<HttpResponseMessage> _factory;

      public CancelWithIOExceptionHandler(Func<HttpResponseMessage> factory) => _factory = factory;

      protected override Task<HttpResponseMessage> SendAsync(
          HttpRequestMessage request, CancellationToken cancellationToken) =>
          Task.FromResult(_factory());
    }

    private sealed class CancelThenThrowIOExceptionStream : Stream
    {
      private readonly byte[] _chunk;
      private readonly Action _onSecondRead;
      private bool _sentChunk;

      public CancelThenThrowIOExceptionStream(byte[] chunk, Action onSecondRead)
      {
        _chunk = chunk;
        _onSecondRead = onSecondRead;
      }

      public override int Read(byte[] buffer, int offset, int count)
      {
        if (!_sentChunk)
        {
          _sentChunk = true;
          int n = Math.Min(count, _chunk.Length);
          Array.Copy(_chunk, 0, buffer, offset, n);
          return n;
        }
        _onSecondRead();
        throw new IOException("Connection aborted by cancellation.");
      }

      public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
          Task.FromResult(Read(buffer, offset, count));

      public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
      {
        byte[] tmp = new byte[buffer.Length];
        int n = Read(tmp, 0, tmp.Length);
        tmp.AsSpan(0, n).CopyTo(buffer.Span);
        return new ValueTask<int>(n);
      }

      public override bool CanRead => true;
      public override bool CanSeek => false;
      public override bool CanWrite => false;
      public override long Length => throw new NotSupportedException();
      public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
      public override void Flush() { }
      public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
      public override void SetLength(long value) => throw new NotSupportedException();
      public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    #endregion
  }
}
