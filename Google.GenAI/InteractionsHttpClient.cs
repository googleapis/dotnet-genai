// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;

namespace Google.GenAI
{
    internal sealed class InteractionsHttpClient : Google.GenAI.Interactions.Utils.IGenAIHttpClient
    {
        private static readonly char[] InvalidPrefixChars = { '\\', '?', '#', '%' };

        private readonly HttpClient _httpClient;
        private readonly ICredential? _credential;
        private readonly TimeSpan? _timeout;
        private readonly string? _escapedApiVersionPrefix;
        private readonly string? _unescapedApiVersionPrefix;

        /// <param name="httpClient">The shared HTTP client used to send requests.</param>
        /// <param name="credential">Optional credential used to attach Bearer tokens when no auth header is set.</param>
        /// <param name="timeout">
        /// Deadline for receiving response headers (the shared HttpClient has no Timeout of its
        /// own). Null relies on the HttpClient's own Timeout.
        /// </param>
        /// <param name="unescapedApiVersionPrefix">
        /// Optional multi-segment Vertex AI API version path prefix whose percent-encoded form
        /// should be restored when it appears as the leading API version segment of a request path.
        /// </param>
        public InteractionsHttpClient(
            HttpClient httpClient,
            ICredential? credential = null,
            TimeSpan? timeout = null,
            string? unescapedApiVersionPrefix = null)
        {
            _httpClient = httpClient;
            _credential = credential;
            _timeout = timeout;
            if (!string.IsNullOrEmpty(unescapedApiVersionPrefix))
            {
                _unescapedApiVersionPrefix = EscapePathSegments(unescapedApiVersionPrefix!);
                _escapedApiVersionPrefix = Uri.EscapeDataString(unescapedApiVersionPrefix);
            }
        }

        private static string EscapePathSegments(string path)
        {
            if (path.IndexOfAny(InvalidPrefixChars) >= 0 || path.Any(char.IsControl))
            {
                throw new ArgumentException(
                    "API version prefix must not contain control characters, '\\', '?', '#', or '%'.",
                    nameof(path));
            }
            string[] segments = path.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (string.IsNullOrWhiteSpace(segment) || segment == "." || segment == "..")
                {
                    throw new ArgumentException(
                        "API version prefix must not contain empty, blank, '.', or '..' path segments.",
                        nameof(path));
                }
                segments[i] = Uri.EscapeDataString(segment);
            }
            return string.Join("/", segments);
        }

        private static string? TryUnescapeApiVersionPrefix(string path, string escapedPrefix, string unescapedPrefix)
        {
            string rootMatch = "/" + escapedPrefix;
            if (path.Equals(rootMatch, StringComparison.Ordinal) ||
                path.StartsWith(rootMatch + "/", StringComparison.Ordinal))
            {
                return "/" + unescapedPrefix + path.Substring(rootMatch.Length);
            }

            string uploadMatch = "/upload/" + escapedPrefix;
            if (path.Equals(uploadMatch, StringComparison.Ordinal) ||
                path.StartsWith(uploadMatch + "/", StringComparison.Ordinal))
            {
                return "/upload/" + unescapedPrefix + path.Substring(uploadMatch.Length);
            }

            return null;
        }

        public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
        {
            if (request.RequestUri != null && !string.IsNullOrEmpty(_escapedApiVersionPrefix))
            {
                string? rewrittenPath = TryUnescapeApiVersionPrefix(
                    request.RequestUri.AbsolutePath,
                    _escapedApiVersionPrefix!,
                    _unescapedApiVersionPrefix!);
                if (rewrittenPath != null)
                {
                    string authority = request.RequestUri.GetLeftPart(UriPartial.Authority);
                    request.RequestUri = new Uri(
                        authority + rewrittenPath + request.RequestUri.Query + request.RequestUri.Fragment);
                }
            }

            if (!request.Headers.Contains("Authorization") && !request.Headers.Contains("x-goog-api-key") && _credential != null)
            {
                string? token = await _credential.GetAccessTokenForRequestAsync(
                    request.RequestUri?.AbsoluteUri, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrEmpty(token))
                {
                    throw new InvalidOperationException("Failed to obtain access token from credentials.");
                }

                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? token : "Bearer " + token
                );
            }

            // Matches HttpClient.Timeout semantics with ResponseHeadersRead: bounds the wait for
            // response headers (i.e. the whole call for unary), not later reads of a stream body.
            using var timeoutCts = HttpApiClient.CreateTimeoutCancellationTokenSource(
                _timeout, cancellationToken, out CancellationToken effectiveToken);
            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, effectiveToken).ConfigureAwait(false);
        }

        public async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
        {
            HttpRequestMessage clone = new HttpRequestMessage(request.Method, request.RequestUri);

            if (request.Content != null)
            {
                clone.Content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync());
                if (request.Content.Headers != null)
                {
                    foreach (var h in request.Content.Headers)
                    {
                        clone.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
                    }
                }
            }

            foreach (KeyValuePair<string, IEnumerable<string>> header in request.Headers)
            {
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

#if NETSTANDARD2_0
            foreach (KeyValuePair<string, object?> prop in request.Properties)
            {
                if (!clone.Properties.ContainsKey(prop.Key))
                {
                    clone.Properties[prop.Key] = prop.Value;
                }
            }
#else
            foreach (KeyValuePair<string, object?> prop in request.Options)
            {
                clone.Options.TryAdd(prop.Key, prop.Value);
            }
#endif

            return clone;
        }
    }
}
