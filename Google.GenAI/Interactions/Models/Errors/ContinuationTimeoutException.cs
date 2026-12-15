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
    using System;

    /// <summary>
    /// The per-call <c>timeout</c> of <c>Interactions.CreateAsync</c> ran out before automatic
    /// continuation finished.
    /// </summary>
    /// <remarks>
    /// When it expires after progress it is the <see cref="Exception.InnerException"/> of the
    /// <see cref="ContinuationInterruptedException"/> that is thrown instead, which carries the
    /// token to resume from.
    /// </remarks>
    public class ContinuationTimeoutException : TimeoutException
    {
        public ContinuationTimeoutException(string message) : base(message)
        {
        }

        public ContinuationTimeoutException(string message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }
}
