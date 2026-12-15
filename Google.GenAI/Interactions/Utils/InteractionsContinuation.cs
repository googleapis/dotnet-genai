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

#nullable enable
namespace Google.GenAI.Interactions.Utils
{
    using Google.GenAI.Interactions.Models.Errors;
    using Google.GenAI.Interactions.Models.Interactions;
    using Google.GenAI.Interactions.Models.Requests;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The per-call wall-clock budget of one logical <c>Interactions.CreateAsync</c> call.
    /// </summary>
    /// <remarks>
    /// A per-call <c>timeout</c> bounds the whole call rather than each continuation hop (HTTP
    /// request): the deadline is fixed when the call starts, every hop is sent with the time
    /// left, and no further hop starts once it has passed. When automatic continuation is not
    /// running (opt-out, background or agent calls) the timeout is a plain per-request timeout
    /// and the deadline never expires.
    /// </remarks>
    internal sealed class CallDeadline
    {
        private readonly TimeSpan? _timeout;
        private readonly Func<double> _clock;
        private readonly double? _deadline;

        public CallDeadline(TimeSpan? timeout, bool enabled = true, Func<double>? clock = null)
        {
            if (timeout == System.Threading.Timeout.InfiniteTimeSpan)
            {
                timeout = null;
            }
            _timeout = timeout;
            _clock = clock ?? InteractionsContinuation.MonotonicSeconds;
            if (enabled && timeout.HasValue)
            {
                _deadline = _clock() + timeout.Value.TotalSeconds;
            }
        }

        /// <summary>The per-call <c>timeout</c> this deadline was created from.</summary>
        public TimeSpan? Timeout => _timeout;

        /// <summary>Time left before the deadline, or null if unbounded.</summary>
        public TimeSpan? Remaining =>
            _deadline.HasValue ? TimeSpan.FromSeconds(_deadline.Value - _clock()) : (TimeSpan?)null;

        public bool Expired
        {
            get
            {
                TimeSpan? remaining = Remaining;
                return remaining.HasValue && remaining.Value <= TimeSpan.Zero;
            }
        }

        /// <summary>The timeout to send with the next hop (the time left, if bounded).</summary>
        public TimeSpan? HopTimeout
        {
            get
            {
                TimeSpan? remaining = Remaining;
                if (!remaining.HasValue)
                {
                    return _timeout;
                }
                return remaining.Value < TimeSpan.Zero ? TimeSpan.Zero : remaining.Value;
            }
        }

        /// <summary>Throws <see cref="ContinuationTimeoutException"/> once the deadline has passed.</summary>
        public void Check()
        {
            if (Expired)
            {
                throw new ContinuationTimeoutException(
                    $"Interactions.CreateAsync timed out after {_timeout} before automatic continuation" +
                    " finished. Increase the timeout (it bounds the whole call, across continuation" +
                    " hops) or resume from the continuation token.");
            }
        }
    }

    /// <summary>
    /// A validated and normalized <c>Interactions.CreateAsync</c> request, and the builder for the
    /// body of each continuation hop.
    /// </summary>
    internal sealed class ContinuationRequest
    {
        private ContinuationRequest(
            CreateInteractionRequestBody body,
            bool stream,
            bool store,
            string? callerToken,
            bool enableContinuation)
        {
            Body = body;
            Stream = stream;
            Store = store;
            CallerToken = callerToken;
            EnableContinuation = enableContinuation;
        }

        /// <summary>The body of the initial hop.</summary>
        public CreateInteractionRequestBody Body { get; }

        public bool Stream { get; }

        /// <summary>Whether hops are stored on the server (<c>Store != false</c>).</summary>
        public bool Store { get; }

        /// <summary>The caller's own <c>continuation_token</c>, if any.</summary>
        public string? CallerToken { get; }

        /// <summary>Whether the SDK runs the continuation loop for this call.</summary>
        public bool EnableContinuation { get; }

        /// <summary>Validates and normalizes the arguments of <c>CreateAsync</c>.</summary>
        /// <exception cref="ArgumentException">
        /// <c>automaticContinuation</c> is explicitly false on a background interaction.
        /// </exception>
        public static ContinuationRequest FromCreateArgs(
            CreateInteractionRequestBody body, bool? automaticContinuation)
        {
            bool isBackground = InteractionsContinuation.IsBackground(body);
            bool stream = InteractionsContinuation.IsStream(body);
            bool store = InteractionsContinuation.IsStored(body);
            string? callerToken = InteractionsContinuation.CallerToken(body);
            if (isBackground && automaticContinuation == false)
            {
                throw new ArgumentException(
                    InteractionsContinuation.AutoContinueAndBackgroundError, "options");
            }
            bool enable = (automaticContinuation ?? true) && !isBackground && body.CreateModelInteraction != null;
            return new ContinuationRequest(body, stream, store, callerToken, enable);
        }

        /// <summary>Returns the body for the initial hop (no token) or a continuation hop.</summary>
        public CreateInteractionRequestBody HopBody(string? token, string? tokenOwnerId) =>
            token == null ? Body : InteractionsContinuation.ContinuationBody(Body, token, tokenOwnerId);
    }

    /// <summary>What was observed during one hop (HTTP request) of a continuation stream.</summary>
    internal sealed class InteractionStreamHop
    {
        /// <summary>The continuation token and owner id this hop was requested with.</summary>
        public string? StartToken;
        public string? StartTokenOwnerId;

        /// <summary>
        /// Latest resumable token; seeded with <see cref="StartToken"/> so a disconnect before the
        /// hop's first checkpoint retries from the hop start.
        /// </summary>
        public string? Token;

        /// <summary>
        /// The interaction that issued <see cref="Token"/>. With store enabled the server only
        /// accepts a token together with the interaction that issued it as
        /// <c>previous_interaction_id</c>, so a retry of the seed token keeps the seed's owner even
        /// after this hop's own interaction was created.
        /// </summary>
        public string? TokenOwnerId;

        /// <summary>This hop's own interaction id, once known.</summary>
        public string? InteractionId;

        /// <summary>Latest status observed during the hop, or null if none arrived yet.</summary>
        public string? Status;

        /// <summary>Whether the HTTP stream was opened (response headers received).</summary>
        public bool StreamOpened;

        /// <summary>Whether output events were yielded since the latest checkpoint token.</summary>
        public bool ContentSinceCheckpoint;
    }

    /// <summary>
    /// State of a streaming <c>Interactions.CreateAsync</c> call with automatic continuation.
    /// </summary>
    /// <remarks>
    /// A stream is made of one or more hops (HTTP requests). Per-hop state lives in a
    /// <see cref="InteractionStreamHop"/> replaced wholesale by <see cref="StartHop"/>, so per-hop fields
    /// cannot leak across hops. Loop state (the next resume token and owner id, the no-progress
    /// reconnect counter and the pending transport error) persists across hops.
    /// </remarks>
    internal sealed class InteractionStreamContinuation
    {
        private readonly string? _initialToken;
        private readonly bool _store;
        private readonly List<string> _hopIds = new List<string>();
        private string? _nextToken;
        private string? _nextTokenOwnerId;
        private int _noProgressReconnects;
        private Exception? _lastError;
        private InteractionStreamHop _hop;

        public InteractionStreamContinuation(string? initialContinuationToken = null, bool store = true)
        {
            _nextToken = initialContinuationToken;
            _initialToken = initialContinuationToken;
            _store = store;
            _hop = new InteractionStreamHop { StartToken = initialContinuationToken, Token = initialContinuationToken };
        }

        /// <summary>The ids of every hop's interaction, in order.</summary>
        public IReadOnlyList<string> HopIds => _hopIds;

        internal InteractionStreamHop CurrentHop => _hop;

        /// <summary>Starts a new hop and returns the token and token owner id to request.</summary>
        public (string? Token, string? TokenOwnerId) StartHop(bool streamOpened = false)
        {
            _hop = new InteractionStreamHop
            {
                StartToken = _nextToken,
                StartTokenOwnerId = _nextTokenOwnerId,
                Token = _nextToken,
                TokenOwnerId = _nextTokenOwnerId,
                StreamOpened = streamOpened,
            };
            return (_nextToken, _nextTokenOwnerId);
        }

        /// <summary>Marks that the current hop's HTTP stream was opened.</summary>
        public void MarkStreamOpened() => _hop.StreamOpened = true;

        /// <summary>Records one streamed SSE event and returns it.</summary>
        public InteractionSSEStreamEvent Observe(InteractionSSEStreamEvent ev)
        {
            InteractionStreamHop hop = _hop;
            hop.StreamOpened = true;
            string? eventInteractionId = InteractionsContinuation.EventInteractionId(ev);
            if (eventInteractionId != null)
            {
                hop.InteractionId = eventInteractionId;
                if (!_hopIds.Contains(eventInteractionId))
                {
                    _hopIds.Add(eventInteractionId);
                }
            }
            string? previousToken = hop.Token;
            InteractionsContinuation.ExtractHopContinuationState(ev, ref hop.Status, ref hop.Token);
            if (hop.Token != null && hop.Token != previousToken)
            {
                hop.TokenOwnerId = hop.InteractionId;
            }
            hop.ContentSinceCheckpoint =
                InteractionsContinuation.HasContentSinceCheckpoint(ev, hop.ContentSinceCheckpoint);
            return ev;
        }

        private bool CanResumeHop()
        {
            // Resuming from the checkpoint would re-generate (and duplicate) any output yielded
            // since it.
            InteractionStreamHop hop = _hop;
            return !hop.ContentSinceCheckpoint &&
                InteractionsContinuation.CanResumeStreamHop(hop.Status, hop.Token);
        }

        /// <summary>
        /// The exception to throw when the stream gives up with <paramref name="error"/>: wrapped
        /// in <see cref="ContinuationInterruptedException"/> if the server issued a resumable token
        /// during this call (a completed <c>requires_continuation</c> hop or a mid-hop checkpoint),
        /// otherwise <paramref name="error"/> itself.
        /// </summary>
        internal Exception Fail(Exception error)
        {
            InteractionStreamHop hop = _hop;
            string? token = InteractionsContinuation.CanResumeStreamHop(hop.Status, hop.Token) ? hop.Token : null;
            if (token == null || token == _initialToken)
            {
                return error;
            }
            return new ContinuationInterruptedException(
                $"Automatic continuation of the stream was interrupted: {error.Message}. The" +
                " continuation token can be used to resume (output yielded after a mid-hop" +
                " checkpoint is re-generated).",
                error,
                partialInteraction: null,
                continuationToken: token,
                interactionId: _store ? hop.TokenOwnerId : null,
                continuationIds: _hopIds);
        }

        /// <summary>
        /// Ends the current hop and returns true if another hop should start. Throws
        /// <paramref name="error"/> (or the pending prior disconnect error) when the stream cannot
        /// safely resume or exceeds <see cref="InteractionsContinuation.MaxStreamReconnectsWithoutProgress"/>,
        /// wrapped per <see cref="Fail"/>.
        /// </summary>
        public bool EndHop(Exception? error = null)
        {
            InteractionStreamHop hop = _hop;
            if (error is ContinuationTimeoutException)
            {
                throw Fail(error);
            }
            if (error != null && !hop.StreamOpened)
            {
                // Pre-stream HTTP status or validation errors (already retried by the retry
                // layer) must propagate immediately; only connection errors resume.
                if (!InteractionsContinuation.IsConnectionError(error))
                {
                    throw Fail(error);
                }
            }

            if (!CanResumeHop())
            {
                if (error != null)
                {
                    throw Fail(error);
                }
                return false;
            }

            if (hop.Status == "requires_continuation" && hop.Token == hop.StartToken)
            {
                // The hop finished but handed back the token it was started with: resuming would
                // loop forever without progress.
                if (error != null)
                {
                    throw Fail(error);
                }
                return false;
            }

            _noProgressReconnects = InteractionsContinuation.NextNoProgressReconnects(
                _noProgressReconnects, hop.Status, hop.StartToken, hop.Token);
            if (_noProgressReconnects == 0)
            {
                _lastError = null;
            }
            if (error != null)
            {
                _lastError = error;
            }
            if (_noProgressReconnects > InteractionsContinuation.MaxStreamReconnectsWithoutProgress)
            {
                if (_lastError != null)
                {
                    throw Fail(_lastError);
                }
                return false;
            }

            _nextToken = hop.Token;
            _nextTokenOwnerId = hop.TokenOwnerId;
            return true;
        }
    }

    /// <summary>
    /// Automatic continuation for <c>Interactions.CreateAsync</c>: request shaping, the unary hop
    /// loop and merge, and the streaming hop/checkpoint policy. Mirrors the Python SDK's
    /// <c>_interactions_continuation.py</c>.
    /// </summary>
    internal static class InteractionsContinuation
    {
        /// <summary>
        /// Maximum consecutive reconnects after a mid-hop disconnect that made no progress (no new
        /// checkpoint token since the hop's start token).
        /// </summary>
        public const int MaxStreamReconnectsWithoutProgress = 3;

        internal const string AutoContinueAndBackgroundError =
            "automaticContinuation=false cannot be used with background=true.";

        internal const string IncompleteContinuationWarning =
            "Interaction stopped before completion (status='requires_continuation') with a" +
            " continuation_token because the per-request decode token limit was reached. To resume" +
            " decoding automatically, pass automaticContinuation=true (note: each continuation hop" +
            " re-prefills and bills input tokens), or use background=true (the most cost-efficient" +
            " option for server-managed continuation), or resume manually by passing" +
            " continuation_token to Interactions.CreateAsync (with previous_interaction_id set to" +
            " this interaction's id and no input, or with the original input when store=false).";

        private static readonly HashSet<string?> ResumableStreamHopStatuses =
            new HashSet<string?> { null, "in_progress", "requires_continuation" };

        private static int _incompleteContinuationWarned;

        /// <summary>
        /// Monotonic clock in seconds used by <see cref="CallDeadline"/>; replaceable in tests.
        /// </summary>
        internal static Func<double> MonotonicSeconds = DefaultMonotonicSeconds;

        private static double DefaultMonotonicSeconds() =>
            Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        #region Entry point

        /// <summary>
        /// Runs one <c>CreateAsync</c> call: sends the initial hop with <paramref name="sendOnce"/>
        /// and, when automatic continuation is enabled, follows <c>requires_continuation</c> hops
        /// (merging unary responses, or chaining stream events).
        /// </summary>
        internal static async Task<CreateInteractionResponse> CreateAsync(
            Func<CreateInteractionRequest, Google.GenAI.Interactions.Utils.Retries.RetryConfig?, CancellationToken, Task<CreateInteractionResponse>> sendOnce,
            CreateInteractionRequestBody body,
            string? apiVersion,
            Google.GenAI.Interactions.Utils.Retries.RetryConfig? retryConfig,
            CancellationToken userToken,
            bool? automaticContinuation,
            TimeSpan? timeout)
        {
            RequestTimeout.Validate(timeout, "options");
            ContinuationRequest prepared = ContinuationRequest.FromCreateArgs(body, automaticContinuation);
            var deadline = new CallDeadline(timeout, enabled: prepared.EnableContinuation);

            Task<(CreateInteractionResponse Response, HopEnumerator? Stream)> SendHop(
                string? token, string? tokenOwnerId, CancellationToken hopUserToken) =>
                SendHopAsync(sendOnce, prepared.HopBody(token, tokenOwnerId), apiVersion, retryConfig,
                             hopUserToken, deadline);

            var (response, stream) = await SendHop(null, null, userToken).ConfigureAwait(false);
            if (stream != null)
            {
                Func<IAsyncEnumerator<InteractionSSEStreamEvent>, IAsyncEnumerable<InteractionSSEStreamEvent>>? events = null;
                if (prepared.Stream && prepared.EnableContinuation)
                {
                    events = firstHop => WrapStreamContinuation(
                        firstHop, SendHop, prepared.CallerToken, deadline, userToken, prepared.Store);
                }
                else if (prepared.Stream && prepared.CallerToken == null)
                {
                    events = WrapStreamIncompleteWarning;
                }
                response.InteractionSSEStreamEvent = new FirstHopStream(stream, events);
            }
            if (prepared.Stream)
            {
                return response;
            }

            Interaction? interaction = response.Interaction;
            if (interaction == null)
            {
                return response;
            }
            if (prepared.EnableContinuation)
            {
                response.Interaction = await ContinueUnaryAsync(
                    interaction,
                    async (token, tokenOwnerId) =>
                    {
                        var (hop, unexpectedStream) = await SendHop(token, tokenOwnerId, userToken).ConfigureAwait(false);
                        if (unexpectedStream != null)
                        {
                            await DisposeQuietlyAsync(unexpectedStream).ConfigureAwait(false);
                        }
                        else
                        {
                            DisposeQuietly(hop.HttpMeta?.Response);
                        }
                        DisposeQuietly(hop.HttpMeta?.Request);
                        return hop.Interaction
                            ?? throw new InvalidOperationException("The continuation hop did not return an interaction.");
                    },
                    prepared.CallerToken,
                    deadline,
                    userToken,
                    prepared.Store).ConfigureAwait(false);
                return response;
            }
            if (prepared.CallerToken == null)
            {
                WarnIfIncompleteUnary(interaction);
            }
            return response;
        }

        /// <summary>
        /// Sends one hop with the time left on <paramref name="deadline"/> as its request timeout.
        /// A hop that is cancelled by that timeout (rather than by <paramref name="userToken"/>)
        /// fails with <see cref="ContinuationTimeoutException"/>. A streamed hop stays bounded by
        /// the timeout while its events are read.
        /// </summary>
        private static async Task<(CreateInteractionResponse Response, HopEnumerator? Stream)> SendHopAsync(
            Func<CreateInteractionRequest, Google.GenAI.Interactions.Utils.Retries.RetryConfig?, CancellationToken, Task<CreateInteractionResponse>> sendOnce,
            CreateInteractionRequestBody hopBody,
            string? apiVersion,
            Google.GenAI.Interactions.Utils.Retries.RetryConfig? retryConfig,
            CancellationToken userToken,
            CallDeadline deadline)
        {
            var request = new CreateInteractionRequest { Body = hopBody, ApiVersion = apiVersion };
            TimeSpan? hopTimeout = deadline.HopTimeout;
            CancellationTokenSource? cts = hopTimeout.HasValue
                ? CancellationTokenSource.CreateLinkedTokenSource(userToken)
                : null;
            try
            {
                cts?.CancelAfter(ClampTimeout(hopTimeout.GetValueOrDefault()));
                CreateInteractionResponse response = await sendOnce(
                    request, retryConfig, cts?.Token ?? userToken).ConfigureAwait(false);
                if (response.InteractionSSEStreamEvent is IAsyncEnumerable<InteractionSSEStreamEvent> stream)
                {
                    var owner = new HopEnumerator(stream, response.HttpMeta?.Response, cts, userToken, deadline);
                    cts = null;
                    return (response, owner);
                }
                return (response, null);
            }
            catch (Exception e) when (cts != null && IsHopTimeout(e, cts, userToken))
            {
                // Cancelled by the hop timeout (the time left on the call), not by the caller.
                throw HopTimedOut(deadline, e);
            }
            catch (OperationCanceledException e) when (RequestTimeout.IsCancelledBy(e, userToken))
            {
                throw new OperationCanceledException(e.Message, e, userToken);
            }
            finally
            {
                cts?.Dispose();
            }
        }

        private static bool IsHopTimeout(
            Exception error, CancellationTokenSource hopTimeout, CancellationToken userToken,
            CancellationToken enumeratorToken = default) =>
            hopTimeout.IsCancellationRequested && !userToken.IsCancellationRequested &&
            !enumeratorToken.IsCancellationRequested && IsCancellation(error);

        private static ContinuationTimeoutException HopTimedOut(CallDeadline deadline, Exception error)
        {
            string message = deadline.Remaining.HasValue
                ? $"Interactions.CreateAsync timed out after {deadline.Timeout} before automatic" +
                  " continuation finished. Increase the timeout (it bounds the whole call, across" +
                  " continuation hops) or resume from the continuation token."
                : $"Interactions.CreateAsync timed out after {deadline.Timeout}.";
            return new ContinuationTimeoutException(message, error);
        }

        private sealed class HopEnumerator : IAsyncEnumerator<InteractionSSEStreamEvent>
        {
            private readonly IAsyncEnumerable<InteractionSSEStreamEvent> _stream;
            private readonly HttpResponseMessage? _response;
            private readonly CancellationTokenSource? _hopTimeout;
            private readonly CancellationToken _userToken;
            private readonly CallDeadline _deadline;
            private IAsyncEnumerator<InteractionSSEStreamEvent>? _inner;
            private CancellationToken _enumeratorToken;
            private int _disposed;

            public HopEnumerator(
                IAsyncEnumerable<InteractionSSEStreamEvent> stream,
                HttpResponseMessage? response,
                CancellationTokenSource? hopTimeout,
                CancellationToken userToken,
                CallDeadline deadline)
            {
                _stream = stream;
                _response = response;
                _hopTimeout = hopTimeout;
                _userToken = userToken;
                _deadline = deadline;
            }

            public void Open(CancellationToken cancellationToken)
            {
                _enumeratorToken = cancellationToken;
                _inner = _stream.GetAsyncEnumerator(cancellationToken);
            }

            public InteractionSSEStreamEvent Current => _inner!.Current;

            public async ValueTask<bool> MoveNextAsync()
            {
                try
                {
                    return await _inner!.MoveNextAsync().ConfigureAwait(false);
                }
                catch (Exception e) when (
                    _hopTimeout != null && IsHopTimeout(e, _hopTimeout, _userToken, _enumeratorToken))
                {
                    throw HopTimedOut(_deadline, e);
                }
                catch (OperationCanceledException e) when (RequestTimeout.IsCancelledBy(e, _userToken))
                {
                    throw new OperationCanceledException(e.Message, e, _userToken);
                }
                catch (OperationCanceledException e) when (RequestTimeout.IsCancelledBy(e, _enumeratorToken))
                {
                    throw new OperationCanceledException(e.Message, e, _enumeratorToken);
                }
            }

            public void DisposeUnopenedQuietly()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }
                try
                {
                    DisposeResources();
                }
                catch (Exception)
                {
                }
            }

            public async ValueTask DisposeAsync()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }
                try
                {
                    if (_inner != null)
                    {
                        await _inner.DisposeAsync().ConfigureAwait(false);
                    }
                }
                finally
                {
                    DisposeResources();
                }
            }

            private void DisposeResources()
            {
                try
                {
                    _response?.Dispose();
                }
                finally
                {
                    _hopTimeout?.Dispose();
                }
            }
        }

        /// <summary>
        /// Events produced from a first hop whose enumerator is opened when enumeration starts and
        /// disposed once with the enumeration, even if it ends before the first move or the events
        /// already released it.
        /// </summary>
        private sealed class FirstHopStream : IAsyncEnumerable<InteractionSSEStreamEvent>
        {
            private readonly HopEnumerator _firstHop;
            private readonly Func<IAsyncEnumerator<InteractionSSEStreamEvent>, IAsyncEnumerable<InteractionSSEStreamEvent>>? _events;
            private int _claimed;

            public FirstHopStream(
                HopEnumerator firstHop,
                Func<IAsyncEnumerator<InteractionSSEStreamEvent>, IAsyncEnumerable<InteractionSSEStreamEvent>>? events)
            {
                _firstHop = firstHop;
                _events = events;
            }

            public IAsyncEnumerator<InteractionSSEStreamEvent> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            {
                if (Interlocked.Exchange(ref _claimed, 1) != 0)
                {
                    return new EmptyEnumerator();
                }
                try
                {
                    // Synchronous acquisition cannot await the reader's cleanup if setup fails.
                    IAsyncEnumerator<InteractionSSEStreamEvent>? events = _events?.Invoke(_firstHop)
                        .GetAsyncEnumerator(cancellationToken);
                    var enumerator = new Enumerator(events, _firstHop);
                    _firstHop.Open(cancellationToken);
                    return enumerator;
                }
                catch
                {
                    _firstHop.DisposeUnopenedQuietly();
                    throw;
                }
            }

            private sealed class Enumerator : IAsyncEnumerator<InteractionSSEStreamEvent>
            {
                private const int Idle = 0;
                private const int Moving = 1;
                private const int Disposing = 2;
                private const int Disposed = 3;

                private readonly IAsyncEnumerator<InteractionSSEStreamEvent>? _events;
                private readonly IAsyncEnumerator<InteractionSSEStreamEvent> _firstHop;
                private int _state;

                public Enumerator(
                    IAsyncEnumerator<InteractionSSEStreamEvent>? events,
                    IAsyncEnumerator<InteractionSSEStreamEvent> firstHop)
                {
                    _events = events;
                    _firstHop = firstHop;
                }

                public InteractionSSEStreamEvent Current => (_events ?? _firstHop).Current;

                public async ValueTask<bool> MoveNextAsync()
                {
                    int state = Interlocked.CompareExchange(ref _state, Moving, Idle);
                    if (state == Disposed)
                    {
                        return false;
                    }
                    if (state != Idle)
                    {
                        throw new InvalidOperationException("The enumerator cannot move while another operation on it is pending.");
                    }
                    bool hasNext = false;
                    try
                    {
                        hasNext = await (_events ?? _firstHop).MoveNextAsync().ConfigureAwait(false);
                        return hasNext;
                    }
                    finally
                    {
                        if (hasNext)
                        {
                            Volatile.Write(ref _state, Idle);
                        }
                        else
                        {
                            await DisposeCoreAsync(quiet: true).ConfigureAwait(false);
                        }
                    }
                }

                public async ValueTask DisposeAsync()
                {
                    // Rejected before the first hop is released, so a later dispose still releases it.
                    int state = Interlocked.CompareExchange(ref _state, Disposing, Idle);
                    if (state == Disposed)
                    {
                        return;
                    }
                    if (state != Idle)
                    {
                        throw new NotSupportedException("The enumerator cannot be disposed while another operation on it is pending.");
                    }
                    await DisposeCoreAsync(quiet: false).ConfigureAwait(false);
                }

                private async ValueTask DisposeCoreAsync(bool quiet)
                {
                    try
                    {
                        try
                        {
                            if (_events != null)
                            {
                                await _events.DisposeAsync().ConfigureAwait(false);
                            }
                        }
                        finally
                        {
                            await _firstHop.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                    catch (Exception) when (quiet)
                    {
                    }
                    finally
                    {
                        Volatile.Write(ref _state, Disposed);
                    }
                }
            }
        }

        private sealed class EmptyEnumerator : IAsyncEnumerator<InteractionSSEStreamEvent>
        {
            public InteractionSSEStreamEvent Current => throw new InvalidOperationException();

            public ValueTask<bool> MoveNextAsync() => new ValueTask<bool>(false);

            public ValueTask DisposeAsync() => default;
        }

        private static TimeSpan ClampTimeout(TimeSpan timeout)
        {
            if (timeout < TimeSpan.Zero)
            {
                return TimeSpan.Zero;
            }
            TimeSpan max = TimeSpan.FromMilliseconds(int.MaxValue - 1);
            return timeout > max ? max : timeout;
        }

        #endregion

        #region Request shaping

        internal static bool IsBackground(CreateInteractionRequestBody body) =>
            body.CreateModelInteraction?.Background ?? body.CreateAgentInteraction?.Background ?? false;

        internal static bool IsStream(CreateInteractionRequestBody body) =>
            body.CreateModelInteraction?.Stream ?? body.CreateAgentInteraction?.Stream ?? false;

        internal static bool IsStored(CreateInteractionRequestBody body) =>
            body.CreateModelInteraction != null
                ? body.CreateModelInteraction.Store != false
                : body.CreateAgentInteraction?.Store != false;

        internal static string? CallerToken(CreateInteractionRequestBody body) =>
            NonEmpty(body.CreateModelInteraction?.ContinuationToken ?? body.CreateAgentInteraction?.ContinuationToken);

        /// <summary>
        /// Returns the body for a continuation hop resuming from <paramref name="token"/>.
        /// </summary>
        /// <remarks>
        /// With <c>store</c> enabled (the default) the server rebuilds the context from the stored
        /// interaction that issued the token, so the hop sends that interaction as
        /// <c>previous_interaction_id</c> (the server checks the token belongs to it) and omits
        /// <c>input</c>. With <c>store=false</c> nothing is stored, so the original <c>input</c> is
        /// resent with the token instead. <paramref name="tokenOwnerId"/> is null when the token did
        /// not come from an earlier hop (e.g. the caller's own token); the original request is then
        /// resent as-is with the token.
        /// </remarks>
        internal static CreateInteractionRequestBody ContinuationBody(
            CreateInteractionRequestBody body, string token, string? tokenOwnerId)
        {
            if (body.CreateModelInteraction is CreateModelInteraction model)
            {
                CreateModelInteraction copy = model.ShallowClone();
                copy.ContinuationToken = token;
                if (!string.IsNullOrEmpty(tokenOwnerId) && model.Store != false)
                {
                    copy.PreviousInteractionId = tokenOwnerId;
                    copy.Input = null;
                }
                return CreateInteractionRequestBody.CreateCreateModelInteraction(copy);
            }
            if (body.CreateAgentInteraction is CreateAgentInteraction agent)
            {
                CreateAgentInteraction copy = agent.ShallowClone();
                copy.ContinuationToken = token;
                if (!string.IsNullOrEmpty(tokenOwnerId) && agent.Store != false)
                {
                    copy.PreviousInteractionId = tokenOwnerId;
                    copy.Input = null;
                }
                return CreateInteractionRequestBody.CreateCreateAgentInteraction(copy);
            }
            return body;
        }

        #endregion

        #region Unary

        internal static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

        /// <summary>The token to continue from after <paramref name="interaction"/>, or null to stop.</summary>
        internal static string? ShouldContinueUnary(Interaction? interaction)
        {
            if (interaction == null || interaction.Status?.Value != "requires_continuation")
            {
                return null;
            }
            return NonEmpty(interaction.ContinuationToken);
        }

        private static string? NextUnaryHopToken(Interaction hop, string? sentToken)
        {
            string? token = ShouldContinueUnary(hop);
            // The hop handed back the token it was started with: continuing would loop forever
            // without progress.
            return token == sentToken ? null : token;
        }

        /// <summary>
        /// Continues a unary interaction across <c>requires_continuation</c> hops and returns the
        /// merged interaction.
        /// </summary>
        /// <remarks>
        /// A hop that fails after an earlier hop completed throws
        /// <see cref="ContinuationInterruptedException"/> (with the failure as inner exception)
        /// carrying the hops merged so far and the token to resume from, so the output already
        /// produced (and billed) is not lost. Running out of <paramref name="deadline"/> before a hop
        /// starts is such a failure (<see cref="ContinuationTimeoutException"/>). Cancellation
        /// through <paramref name="userToken"/> propagates as-is.
        /// </remarks>
        internal static async Task<Interaction> ContinueUnaryAsync(
            Interaction initialResponse,
            Func<string, string?, Task<Interaction>> createNext,
            string? initialContinuationToken = null,
            CallDeadline? deadline = null,
            CancellationToken userToken = default,
            bool store = true)
        {
            deadline ??= new CallDeadline(null);
            var hops = new List<Interaction> { initialResponse };
            string? sentToken = initialContinuationToken;
            while (true)
            {
                Interaction last = hops[hops.Count - 1];
                string? token = NextUnaryHopToken(last, sentToken);
                if (token == null)
                {
                    return MergeUnaryHops(hops);
                }
                Interaction hop;
                try
                {
                    deadline.Check();
                    hop = await createNext(token, NonEmpty(last.Id)).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (userToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    throw InterruptedUnary(e, hops, token, store);
                }
                hops.Add(hop);
                sentToken = token;
            }
        }

        private static ContinuationInterruptedException InterruptedUnary(
            Exception error, List<Interaction> hops, string token, bool store)
        {
            Interaction partial = MergeUnaryHops(hops);
            return new ContinuationInterruptedException(
                $"Automatic continuation was interrupted after {hops.Count} completed hop(s):" +
                $" {error.Message}. The partial interaction (status 'requires_continuation') and its" +
                " continuation token can be used to resume.",
                error,
                partialInteraction: partial,
                continuationToken: token,
                interactionId: store ? NonEmpty(hops[hops.Count - 1].Id) : null,
                continuationIds: MergeContinuationIds(hops));
        }

        #endregion

        #region Merge

        private static List<Step> StripLeadingUserInputSteps(List<Step> steps)
        {
            int start = 0;
            while (start < steps.Count && steps[start]?.Type?.Value == "user_input")
            {
                start++;
            }
            return start == 0 ? steps : steps.GetRange(start, steps.Count - start);
        }

        internal static List<string> MergeContinuationIds(IEnumerable<Interaction> hops)
        {
            var ids = new List<string>();
            var seen = new HashSet<string>();
            void Add(string? id)
            {
                if (!string.IsNullOrEmpty(id) && seen.Add(id!))
                {
                    ids.Add(id!);
                }
            }
            foreach (Interaction hop in hops)
            {
                if (hop.ContinuationIds != null)
                {
                    foreach (string id in hop.ContinuationIds)
                    {
                        Add(id);
                    }
                }
                Add(hop.Id);
            }
            return ids;
        }

        /// <summary>
        /// Merges automatic continuation hops into a single interaction.
        /// </summary>
        /// <remarks>
        /// Each hop is its own interaction on the server, and only contains the output generated
        /// during that hop. The merged result is a copy of the final hop (so <c>id</c>,
        /// <c>status</c>, <c>continuation_token</c>, <c>updated</c>... refer to it) with the steps
        /// of every hop concatenated, usage summed across hops, and <c>continuation_ids</c> listing
        /// every hop's id. Fields describing the turn's request (<c>previous_interaction_id</c>,
        /// <c>created</c>, <c>input</c>) come from the first hop: later hops point back at the hop
        /// before them, not at the caller's previous turn. The hops themselves are not mutated.
        /// </remarks>
        internal static Interaction MergeUnaryHops(IReadOnlyList<Interaction> hops)
        {
            Interaction final = hops[hops.Count - 1];
            Interaction merged = final.ShallowClone();

            var steps = new List<Step>();
            for (int i = 0; i < hops.Count; i++)
            {
                List<Step>? hopSteps = hops[i].Steps;
                if (hopSteps == null)
                {
                    continue;
                }
                if (i > 0)
                {
                    // Later hops continue the same turn; a repeated user_input step would duplicate
                    // the input and cut OutputText (which stops at the latest user_input step) short.
                    hopSteps = StripLeadingUserInputSteps(hopSteps);
                }
                steps.AddRange(hopSteps);
            }
            merged.OutputText = null;
            merged.OutputImage = null;
            merged.OutputAudio = null;
            merged.OutputVideo = null;
            merged.Steps = steps;
            merged.ContinuationIds = MergeContinuationIds(hops);
            if (hops.Count > 1)
            {
                merged.PreviousInteractionId = hops[0].PreviousInteractionId;
                merged.Created = hops[0].Created;
                merged.Input = hops[0].Input;
            }
            Usage? usage = MergeUsages(
                hops.Select(h => h.Usage).Where(u => u != null).Select(u => u!).ToList(),
                hops[0].Usage);
            if (usage != null)
            {
                merged.Usage = usage;
            }
            return merged;
        }

        /// <summary>Sums token usage across hops, keeping the first hop's input tokens.</summary>
        internal static Usage? MergeUsages(IReadOnlyList<Usage> usages) =>
            usages.Count == 0 ? null : MergeUsages(usages, usages[0]);

        /// <summary>Sums token usage across hops, keeping <paramref name="firstHopUsage"/>'s input tokens.</summary>
        internal static Usage? MergeUsages(IReadOnlyList<Usage> usages, Usage? firstHopUsage)
        {
            if (usages.Count == 0)
            {
                return null;
            }
            Usage merged = usages[usages.Count - 1].ShallowClone();

            merged.TotalCachedTokens = SumTokens(usages, u => u.TotalCachedTokens) ?? merged.TotalCachedTokens;
            merged.TotalInputTokens = SumTokens(usages, u => u.TotalInputTokens) ?? merged.TotalInputTokens;
            merged.TotalOutputTokens = SumTokens(usages, u => u.TotalOutputTokens) ?? merged.TotalOutputTokens;
            merged.TotalThoughtTokens = SumTokens(usages, u => u.TotalThoughtTokens) ?? merged.TotalThoughtTokens;
            merged.TotalTokens = SumTokens(usages, u => u.TotalTokens) ?? merged.TotalTokens;
            merged.TotalToolUseTokens = SumTokens(usages, u => u.TotalToolUseTokens) ?? merged.TotalToolUseTokens;

            merged.CachedTokensByModality = MergeModalityTokens(usages.Select(u => u.CachedTokensByModality));
            merged.InputTokensByModality = MergeModalityTokens(usages.Select(u => u.InputTokensByModality));
            merged.OutputTokensByModality = MergeModalityTokens(usages.Select(u => u.OutputTokensByModality));
            merged.ToolUseTokensByModality = MergeModalityTokens(usages.Select(u => u.ToolUseTokensByModality));
            merged.GroundingToolCount = MergeGroundingToolCounts(usages.Select(u => u.GroundingToolCount));

            merged.InitialInputTokens = firstHopUsage?.InitialInputTokens ?? firstHopUsage?.TotalInputTokens;
            return merged;
        }

        private static int? SumTokens(IReadOnlyList<Usage> usages, Func<Usage, int?> tokens)
        {
            int? sum = null;
            foreach (Usage usage in usages)
            {
                if (tokens(usage) is int value)
                {
                    sum = (sum ?? 0) + value;
                }
            }
            return sum;
        }

        private static List<ModalityTokens>? MergeModalityTokens(IEnumerable<List<ModalityTokens>?> lists)
        {
            List<ModalityTokens>? merged = null;
            var index = new Dictionary<string, int>();
            foreach (List<ModalityTokens>? list in lists)
            {
                if (list == null)
                {
                    continue;
                }
                merged ??= new List<ModalityTokens>();
                foreach (ModalityTokens item in list)
                {
                    string key = item.Modality?.Value ?? "";
                    if (!index.TryGetValue(key, out int at))
                    {
                        index[key] = merged.Count;
                        merged.Add(item);
                        continue;
                    }
                    if (item.Tokens.HasValue)
                    {
                        ModalityTokens copy = merged[at].ShallowClone();
                        copy.Tokens = (merged[at].Tokens ?? 0) + item.Tokens.Value;
                        merged[at] = copy;
                    }
                }
            }
            return merged;
        }

        private static List<GroundingToolCount>? MergeGroundingToolCounts(IEnumerable<List<GroundingToolCount>?> lists)
        {
            List<GroundingToolCount>? merged = null;
            var index = new Dictionary<string, int>();
            foreach (List<GroundingToolCount>? list in lists)
            {
                if (list == null)
                {
                    continue;
                }
                merged ??= new List<GroundingToolCount>();
                foreach (GroundingToolCount item in list)
                {
                    string key = item.Type?.Value ?? "";
                    if (!index.TryGetValue(key, out int at))
                    {
                        index[key] = merged.Count;
                        merged.Add(item);
                        continue;
                    }
                    if (item.Count.HasValue)
                    {
                        GroundingToolCount copy = merged[at].ShallowClone();
                        copy.Count = (merged[at].Count ?? 0) + item.Count.Value;
                        merged[at] = copy;
                    }
                }
            }
            return merged;
        }

        #endregion

        #region Streaming

        /// <summary>The id of the interaction (hop) an SSE event belongs to, if present.</summary>
        internal static string? EventInteractionId(InteractionSSEStreamEvent ev)
        {
            InteractionSSEEvent? data = ev.Data;
            if (data == null)
            {
                return null;
            }
            return NonEmpty(data.InteractionStatusUpdate?.InteractionId)
                ?? NonEmpty(data.InteractionCreatedEvent?.Interaction?.Id)
                ?? NonEmpty(data.InteractionCompletedEvent?.Interaction?.Id);
        }

        /// <summary>Extracts status and continuation token updates from one SSE event.</summary>
        internal static void ExtractHopContinuationState(
            InteractionSSEStreamEvent? ev, ref string? hopStatus, ref string? hopContinuationToken)
        {
            InteractionSSEEvent? data = ev?.Data;
            if (data == null)
            {
                return;
            }
            if (data.ErrorEvent != null)
            {
                hopStatus = "error";
                hopContinuationToken = null;
                return;
            }

            InteractionSseEventInteraction? completed = data.InteractionCompletedEvent?.Interaction;
            InteractionSseEventInteraction? interaction = completed ?? data.InteractionCreatedEvent?.Interaction;
            if (interaction != null)
            {
                string? status = NonEmpty(interaction.Status?.Value);
                if (status != null)
                {
                    hopStatus = status;
                }
                string? token = NonEmpty(interaction.ContinuationToken);
                if (completed != null)
                {
                    // The terminal snapshot is authoritative: a missing token clears the hop's seed
                    // token and any earlier mid-hop checkpoint token.
                    hopContinuationToken = token;
                }
                else if (token != null)
                {
                    hopContinuationToken = token;
                }
            }

            InteractionStatusUpdate? statusUpdate = data.InteractionStatusUpdate;
            if (statusUpdate != null)
            {
                string? status = NonEmpty(statusUpdate.Status?.Value);
                if (status != null)
                {
                    hopStatus = status;
                }
                string? token = NonEmpty(statusUpdate.ContinuationToken);
                if (token != null)
                {
                    hopContinuationToken = token;
                }
            }
        }

        /// <summary>Tracks whether output was yielded since the latest resume point.</summary>
        internal static bool HasContentSinceCheckpoint(InteractionSSEStreamEvent ev, bool contentSinceCheckpoint)
        {
            InteractionSSEEvent? data = ev.Data;
            if (data == null)
            {
                return true;
            }
            if (data.InteractionStatusUpdate != null)
            {
                return NonEmpty(data.InteractionStatusUpdate.ContinuationToken) != null
                    ? false
                    : contentSinceCheckpoint;
            }
            if (data.InteractionCompletedEvent != null)
            {
                // The terminal snapshot's token (if any) is a fresh resume point.
                return false;
            }
            if (data.InteractionCreatedEvent != null)
            {
                return contentSinceCheckpoint;
            }
            return true;
        }

        internal static bool CanResumeStreamHop(string? hopStatus, string? hopContinuationToken) =>
            !string.IsNullOrEmpty(hopContinuationToken) && ResumableStreamHopStatuses.Contains(hopStatus);

        /// <summary>Updates the no-progress reconnect counter after a resumable hop ends.</summary>
        internal static int NextNoProgressReconnects(
            int noProgressReconnects, string? hopStatus, string? hopStartToken, string? hopContinuationToken)
        {
            if (hopStatus == "requires_continuation")
            {
                // Clean hop boundary (per-request decode limit reached).
                return 0;
            }
            if (hopContinuationToken != hopStartToken)
            {
                // Dropped mid-hop after a new checkpoint token was received.
                return 0;
            }
            // Dropped mid-hop before any new checkpoint: retry the hop's own token.
            return noProgressReconnects + 1;
        }

        /// <summary>
        /// Whether <paramref name="error"/> is a transport-level failure (as opposed to an API status
        /// error or a validation error) that a stream may resume from.
        /// </summary>
        internal static bool IsConnectionError(Exception error)
        {
            if (error is Google.GenAI.Interactions.Utils.Retries.Retries.RetryableException retryable && retryable.InnerException != null)
            {
                error = retryable.InnerException;
            }
            if (error is global::Google.GenAI.ApiException)
            {
                return false;
            }
            return error is HttpRequestException
                || error is IOException
                || error is System.Net.Sockets.SocketException
                || error is OperationCanceledException;
        }

        private static bool IsCancellation(Exception error)
        {
            if (error is Google.GenAI.Interactions.Utils.Retries.Retries.RetryableException retryable && retryable.InnerException != null)
            {
                error = retryable.InnerException;
            }
            return error is OperationCanceledException;
        }

        /// <summary>
        /// Continues the first hop's events (<paramref name="firstHop"/>, already opened) across
        /// hops automatically.
        /// </summary>
        /// <remarks>
        /// Every event of every hop is yielded verbatim. <paramref name="deadline"/> (if bounded) is
        /// checked before each event and before each new hop; once it has passed the stream stops
        /// with a <see cref="ContinuationTimeoutException"/> (wrapped in
        /// <see cref="ContinuationInterruptedException"/> if resumable). Later hops are sent, and
        /// every hop's events are read, under both <paramref name="userToken"/> and the
        /// enumeration's token, so either one cancels them.
        /// </remarks>
        private static async IAsyncEnumerable<InteractionSSEStreamEvent> WrapStreamContinuation(
            IAsyncEnumerator<InteractionSSEStreamEvent> firstHop,
            Func<string?, string?, CancellationToken, Task<(CreateInteractionResponse Response, HopEnumerator? Stream)>> createNextStream,
            string? initialContinuationToken,
            CallDeadline? deadline,
            CancellationToken userToken,
            bool store = true,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            deadline ??= new CallDeadline(null);
            using CancellationTokenSource? linked = cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(userToken, cancellationToken)
                : null;
            CancellationToken hopUserToken = linked?.Token ?? userToken;
            var state = new InteractionStreamContinuation(initialContinuationToken, store);
            state.StartHop(streamOpened: true);
            IAsyncEnumerator<InteractionSSEStreamEvent>? current = firstHop;
            bool pausedAtYield = false;
            try
            {
                while (true)
                {
                    Exception? error = null;
                    if (current == null)
                    {
                        (string? token, string? tokenOwnerId) = state.StartHop(streamOpened: false);
                        try
                        {
                            deadline.Check();
                            var (next, stream) = await createNextStream(token, tokenOwnerId, hopUserToken)
                                .ConfigureAwait(false);
                            if (stream == null)
                            {
                                DisposeQuietly(next.HttpMeta?.Response);
                                yield break;
                            }
                            current = stream;
                            stream.Open(cancellationToken);
                            state.MarkStreamOpened();
                        }
                        catch (OperationCanceledException e) when (
                            userToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
                        {
                            CancellationToken cancelled = userToken.IsCancellationRequested ? userToken : cancellationToken;
                            if (e.CancellationToken == cancelled)
                            {
                                throw;
                            }
                            throw new OperationCanceledException(e.Message, e, cancelled);
                        }
                        catch (Exception e)
                        {
                            error = e;
                        }
                    }

                    if (error == null)
                    {
                        InteractionSSEStreamEvent? value = null;
                        try
                        {
                            deadline.Check();
                            if (await current!.MoveNextAsync().ConfigureAwait(false))
                            {
                                value = current.Current;
                            }
                        }
                        catch (OperationCanceledException e) when (
                            userToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
                        {
                            CancellationToken cancelled = userToken.IsCancellationRequested ? userToken : cancellationToken;
                            if (e.CancellationToken == cancelled)
                            {
                                throw;
                            }
                            throw new OperationCanceledException(e.Message, e, cancelled);
                        }
                        catch (Exception e)
                        {
                            error = e;
                        }
                        if (value != null)
                        {
                            InteractionSSEStreamEvent observed = state.Observe(value);
                            pausedAtYield = true;
                            yield return observed;
                            pausedAtYield = false;
                            continue;
                        }
                    }
                    if (current != null)
                    {
                        await DisposeQuietlyAsync(current).ConfigureAwait(false);
                        current = null;
                    }

                    if (!state.EndHop(error))
                    {
                        yield break;
                    }
                }
            }
            finally
            {
                if (current != null)
                {
                    // Disposing a suspended iterator skips the statement after its yield.
                    if (pausedAtYield)
                    {
                        await current.DisposeAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        await DisposeQuietlyAsync(current).ConfigureAwait(false);
                    }
                }
            }
        }

        private static async System.Threading.Tasks.Task DisposeQuietlyAsync(IAsyncEnumerator<InteractionSSEStreamEvent> enumerator)
        {
            try
            {
                await enumerator.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The hop is over; a failure to release its stream does not affect the call.
            }
        }

        private static void DisposeQuietly(IDisposable? disposable)
        {
            try
            {
                disposable?.Dispose();
            }
            catch (Exception)
            {
            }
        }

        #endregion

        #region Opt-out warning

        private static void WarnIncompleteContinuation()
        {
            if (Interlocked.Exchange(ref _incompleteContinuationWarned, 1) == 0)
            {
                Trace.TraceWarning(IncompleteContinuationWarning);
            }
        }

        internal static void ResetIncompleteContinuationWarningForTesting() =>
            Interlocked.Exchange(ref _incompleteContinuationWarned, 0);

        internal static bool IncompleteContinuationWarnedForTesting => _incompleteContinuationWarned != 0;

        /// <summary>Emits a one-time warning when unary <c>CreateAsync</c> stops uncontinued.</summary>
        internal static void WarnIfIncompleteUnary(Interaction? interaction)
        {
            if (ShouldContinueUnary(interaction) != null)
            {
                WarnIncompleteContinuation();
            }
        }

        /// <summary>
        /// Yields the events of an opened stream and emits a one-time warning when it is left
        /// uncontinued.
        /// </summary>
        internal static async IAsyncEnumerable<InteractionSSEStreamEvent> WrapStreamIncompleteWarning(
            IAsyncEnumerator<InteractionSSEStreamEvent> stream)
        {
            string? hopStatus = null;
            string? hopContinuationToken = null;
            while (await stream.MoveNextAsync().ConfigureAwait(false))
            {
                InteractionSSEStreamEvent value = stream.Current;
                ExtractHopContinuationState(value, ref hopStatus, ref hopContinuationToken);
                yield return value;
            }
            if (hopStatus == "requires_continuation" && !string.IsNullOrEmpty(hopContinuationToken))
            {
                WarnIncompleteContinuation();
            }
        }

        #endregion
    }
}
