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

//------------------------------------------------------------------------------
// Injected by scripts/sync_speakeasy_outputs.py DO NOT EDIT.
//------------------------------------------------------------------------------

#nullable enable
namespace Google.GenAI.Interactions.Models.Errors
{
    using System;
    using System.Net.Http;

    /// <summary>
    /// Carrier base bridging gaos 5xx errors onto the native
    /// <see cref="Google.GenAI.ServerError"/> hierarchy while preserving the gaos
    /// Message/Request/Response/Body surface.
    /// </summary>
    public abstract class GaosServerError : Google.GenAI.ServerError
    {
        /// <summary>
        /// Error Message
        /// </summary>
        public override string Message { get; }

        /// <summary>
        /// HTTP Request
        /// </summary>
        public HttpRequestMessage Request { get; }

        /// <summary>
        /// HTTP Response
        /// </summary>
        public HttpResponseMessage Response { get; }

        /// <summary>
        /// HTTP response body
        /// </summary>
        public string Body { get; }

        protected GaosServerError(
            string message,
            HttpRequestMessage request,
            HttpResponseMessage response,
            string body
        ) : this(message, request, response, body, null)
        {
        }

        protected GaosServerError(
            string message,
            HttpRequestMessage request,
            HttpResponseMessage response,
            string body,
            Exception? innerException
        ) : base(message, (int)response.StatusCode, response.ReasonPhrase, innerException)
        {
            Message = $"{message.TrimEnd('.')}. Body: {body}.";
            Request = request;
            Response = response;
            Body = body;
        }

        /// <summary>
        /// Detailed Error Message
        /// </summary>
        public override string ToString()
        {
            var innerMessage = string.IsNullOrEmpty(InnerException?.Message) ? "" : $"\n{InnerException.Message}";
            return $"Status: {Response.StatusCode}. {Message}{innerMessage}";
        }
    }
}
