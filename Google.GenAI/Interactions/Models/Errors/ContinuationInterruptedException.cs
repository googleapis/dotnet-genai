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
namespace Google.GenAI.Interactions.Models.Errors
{
    using Google.GenAI.Interactions.Models.Interactions;
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Thrown when Interactions automatic continuation fails after progress.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Interactions.CreateAsync</c> with <c>automaticContinuation</c> enabled (the default) may
    /// make several requests ("hops"), each one resuming the decode from the previous hop's
    /// <c>continuation_token</c>. If a hop fails after the server already produced (and billed)
    /// output in an earlier hop, or after a resumable checkpoint was reached, this exception is
    /// thrown instead of the underlying error so the work is not lost. The underlying error is
    /// <see cref="Exception.InnerException"/>.
    /// </para>
    /// <para>
    /// To resume, pass <see cref="ContinuationToken"/> as <c>continuation_token</c> to
    /// <c>Interactions.CreateAsync</c>: with <c>store</c> enabled (the default), also pass
    /// <see cref="InteractionId"/> as <c>previous_interaction_id</c> and no <c>input</c>; with
    /// <c>store=false</c>, resend the original <c>input</c>.
    /// </para>
    /// </remarks>
    public class ContinuationInterruptedException
        : Google.GenAI.ApiException
    {
        /// <summary>
        /// For unary calls, the interaction merged from the hops that completed (status
        /// <c>requires_continuation</c>, with the resumable <c>continuation_token</c>). Always null
        /// for streams, whose events were already yielded.
        /// </summary>
        public Interaction? PartialInteraction { get; }

        /// <summary>
        /// The latest resumable <c>continuation_token</c>. For streams this may be a mid-hop
        /// checkpoint: resuming from it re-generates any output yielded after the checkpoint.
        /// </summary>
        public string? ContinuationToken { get; }

        /// <summary>
        /// The id of the interaction that issued <see cref="ContinuationToken"/> (the value to
        /// send as <c>previous_interaction_id</c>), or null if unknown or unstored
        /// (<c>Store = false</c>).
        /// </summary>
        public string? InteractionId { get; }

        /// <summary>The ids of every hop created during the call, in order.</summary>
        public IReadOnlyList<string> ContinuationIds { get; }

        public ContinuationInterruptedException(
            string message,
            Exception cause,
            Interaction? partialInteraction = null,
            string? continuationToken = null,
            string? interactionId = null,
            IEnumerable<string>? continuationIds = null
        ) : base(message, (cause as Google.GenAI.ApiException)?.StatusCode ?? 0,
                 (cause as Google.GenAI.ApiException)?.Status, cause)
        {
            PartialInteraction = partialInteraction;
            ContinuationToken = continuationToken;
            InteractionId = interactionId;
            ContinuationIds = continuationIds == null ? new List<string>() : new List<string>(continuationIds);
        }
    }
}
