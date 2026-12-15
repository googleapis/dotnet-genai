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
namespace Google.GenAI.Interactions
{
    using Google.GenAI.Interactions.Hooks;
    using Google.GenAI.Interactions.Models.Components;
    using Google.GenAI.Interactions.Models.Environments;
    using Google.GenAI.Interactions.Models.Errors;
    using Google.GenAI.Interactions.Models.Requests;
    using Google.GenAI.Interactions.Utils;
    using Google.GenAI.Interactions.Utils.Json;
    using Google.GenAI.Interactions.Utils.Retries;
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    public partial interface IFiles
    {
        /// <summary>
        /// Uploads a local file into an environment workspace using the resumable upload protocol.
        /// </summary>
        /// <remarks>The session start request honors <see cref="UploadEnvironmentFileOptions.RetryConfig"/> or the SDK retry configuration; each chunk is sent once.</remarks>
        public Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            string localFilePath,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        );

        /// <summary>
        /// Uploads in-memory byte content into an environment workspace using the resumable upload protocol.
        /// </summary>
        /// <inheritdoc cref="UploadAsync(string, string, string, UploadEnvironmentFileOptions?, CancellationToken)" path="/remarks" />
        public Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            byte[] content,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        );

        /// <summary>
        /// Uploads a stream of data into an environment workspace using the resumable upload protocol.
        /// </summary>
        /// <inheritdoc cref="UploadAsync(string, string, string, UploadEnvironmentFileOptions?, CancellationToken)" path="/remarks" />
        public Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            Stream stream,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        );

        /// <summary>
        /// Downloads binary file content from an environment workspace.
        /// </summary>
        public Task<byte[]> DownloadAsync(
            string environment,
            string path,
            DownloadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        );

        /// <summary>
        /// Downloads binary file content as a stream from an environment workspace.
        /// </summary>
        /// <returns>
        /// A stream that owns the HTTP response. Dispose it when finished reading. The configured timeout and
        /// <paramref name="cancellationToken"/> also bound reads of the stream: asynchronous reads observe them,
        /// synchronous reads check them before starting, and a synchronous read already blocked is not interrupted.
        /// </returns>
        public Task<Stream> DownloadStreamAsync(
            string environment,
            string path,
            DownloadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        );
    }

    public partial class Files
    {
        private static readonly List<string> FileRetryStatusCodes = new List<string>
        {
            "408",
            "409",
            "429",
            "5XX",
        };

        private static string InferMimeType(string path)
        {
            if (MimeTypes.TryGetMimeType(path, out var mimeType))
            {
                return mimeType;
            }
            return "application/octet-stream";
        }

        private sealed class FileExchange : IDisposable
        {
            private bool _ownsMessages = true;

            public FileExchange(HttpMethod method, string url) =>
                Request = new HttpRequestMessage(method, url);

            public HttpRequestMessage Request { get; private set; }
            public HttpResponseMessage? Response { get; set; }

            public void ReplaceRequest(HttpRequestMessage request)
            {
                if (request == null)
                {
                    throw new InvalidOperationException("A request hook returned no request.");
                }
                var previous = Request;
                if (ReferenceEquals(previous, request))
                {
                    return;
                }

                Request = request;
                if (previous.Content != null && ReferenceEquals(previous.Content, request.Content))
                {
                    previous.Content = null;
                }
                previous.Dispose();
            }

            public void TransferOwnership() => _ownsMessages = false;

            public InteractionsApiException CreateApiException(string message, string body, Exception? cause = null)
            {
                var error = new InteractionsApiException(message, Request, Response!, body, cause);
                TransferOwnership();
                return error;
            }

            public void Dispose()
            {
                if (!_ownsMessages)
                {
                    return;
                }
                _ownsMessages = false;
                DisposeMessages(Request, Response);
            }
        }

        private static void DisposeMessages(HttpRequestMessage request, HttpResponseMessage? response)
        {
            try
            {
                response?.Dispose();
            }
            catch
            {
                DisposeAfterFailure(request);
                throw;
            }
            request.Dispose();
        }

        private static void DisposeAfterFailure(IDisposable owner)
        {
            try
            {
                owner.Dispose();
            }
            catch (Exception)
            {
            }
        }

        private static Task<string> ReadFileBodyAsync(FileExchange exchange, CancellationToken cancellationToken)
        {
#if NET8_0_OR_GREATER
            return Utilities.ReadContentAsStringAsync(exchange.Response!, cancellationToken);
#else
            return Utilities.WhenCompletedOrCancelledAsync(
                Utilities.ReadContentAsStringAsync(exchange.Response!), exchange, cancellationToken);
#endif
        }

        private async Task PrepareFileRequestAsync(
            FileExchange exchange,
            string baseUrl,
            string operation,
            CancellationToken cancellationToken)
        {
            if (SDKConfiguration.SecuritySource != null)
            {
                exchange.ReplaceRequest(SecurityApplier.Apply(SDKConfiguration.SecuritySource, exchange.Request));
            }

            var hookCtx = new HookContext(SDKConfiguration, baseUrl, operation, null, SDKConfiguration.SecuritySource, cancellationToken);
            exchange.ReplaceRequest(await SDKConfiguration.Hooks.BeforeRequestAsync(new BeforeRequestContext(hookCtx), exchange.Request).ConfigureAwait(false));
        }

        private async Task<HttpResponseMessage> SendFileRequestAsync(
            FileExchange exchange,
            RequestTimeout requestTimeout,
            RetryConfig? retryConfig,
            CancellationToken cancellationToken)
        {
            if (retryConfig == null || retryConfig.Strategy == RetryConfig.RetryStrategy.NONE)
            {
                return await requestTimeout.SendAsync(token => SDKConfiguration.Client.SendAsync(exchange.Request, token)).ConfigureAwait(false);
            }

            HttpRequestMessage template = exchange.Request;
            HttpRequestMessage? lastAttemptRequest = null;
            try
            {
                Func<int, Task<HttpResponseMessage>> retrySend = async _ =>
                {
                    if (lastAttemptRequest != null)
                    {
                        DisposeAfterFailure(lastAttemptRequest);
                        lastAttemptRequest = null;
                    }
                    var attemptRequest = await SDKConfiguration.Client.CloneAsync(template).ConfigureAwait(false);
                    lastAttemptRequest = attemptRequest;
                    return await requestTimeout.SendAsync(token => SDKConfiguration.Client.SendAsync(attemptRequest, token)).ConfigureAwait(false);
                };
                var retries = new Google.GenAI.Interactions.Utils.Retries.Retries(retrySend, retryConfig, FileRetryStatusCodes, cancellationToken);
                var response = await retries.Run().ConfigureAwait(false);
                if (lastAttemptRequest != null)
                {
                    exchange.ReplaceRequest(lastAttemptRequest);
                    lastAttemptRequest = null;
                }
                return response;
            }
            catch
            {
                if (lastAttemptRequest != null)
                {
                    DisposeAfterFailure(lastAttemptRequest);
                }
                throw;
            }
        }

        private static void NormalizeFileSize(JsonNode? node)
        {
            if (node is JsonObject file && file["size_bytes"] is JsonValue size && size.GetValueKind() == JsonValueKind.Number)
            {
                file["size_bytes"] = size.ToJsonString();
            }
        }

        private static T DeserializeUploadModel<T>(JsonNode node) where T : class
        {
            var json = node.ToJsonString();
            var typeInfo = JsonOptions.GetTypeInfo<T>();
            try
            {
                return JsonSerializer.Deserialize(json, typeInfo) ?? throw new JsonException("Upload metadata cannot be null.");
            }
            catch (Exception error) when (LenientModelReader.IsMalformedValue(error))
            {
                if (LenientModelReader.TryConstructUnvalidated(json, typeInfo, out var result))
                {
                    return result;
                }
                throw;
            }
        }

        private static Models.Environments.GetEnvironmentFilesResponse? ReadUploadMetadata(string body, FileExchange exchange)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }
            try
            {
                var node = JsonNode.Parse(body);
                if (node is JsonObject envelope && envelope.TryGetPropertyValue("files", out var files))
                {
                    if (files is JsonArray items)
                    {
                        foreach (var item in items)
                        {
                            NormalizeFileSize(item);
                        }
                    }
                    return DeserializeUploadModel<Models.Environments.GetEnvironmentFilesResponse>(envelope);
                }
                if (node == null)
                {
                    return null;
                }

                var fileNode = node is JsonObject wrapper && wrapper.TryGetPropertyValue("file", out var selected) ? selected : node;
                NormalizeFileSize(fileNode);
                return new Models.Environments.GetEnvironmentFilesResponse
                {
                    Files = fileNode == null ? null : new List<EnvironmentFile> { DeserializeUploadModel<EnvironmentFile>(fileNode) }
                };
            }
            catch (Exception error) when (LenientModelReader.IsMalformedValue(error) || error is ArgumentException)
            {
                throw exchange.CreateApiException("Failed to deserialize upload response body.", body, error);
            }
        }

        private static readonly char[] InvalidSingleSegmentChars = { '/', '\\', '?', '#' };
        private static readonly char[] InvalidMultiSegmentChars = { '\\', '?', '#' };

        private static void ValidateSinglePathSegment(string value, string paramName)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException($"{paramName} cannot be empty.", paramName);
            }
            if (value == "." || value == ".." || value.IndexOfAny(InvalidSingleSegmentChars) >= 0)
            {
                throw new ArgumentException($"Invalid {paramName}: path traversal segments and reserved URL delimiters are not allowed.", paramName);
            }
        }

        private static string FormatSlashSeparatedPath(string value, string paramName, string emptyMessage)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException(emptyMessage, paramName);
            }
            if (value.IndexOfAny(InvalidMultiSegmentChars) >= 0)
            {
                throw new ArgumentException($"Invalid {paramName}: reserved URL delimiters are not allowed.", paramName);
            }
            string[] segments = value.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment.Length == 0 || segment == "." || segment == "..")
                {
                    throw new ArgumentException($"Invalid {paramName}: empty or dot path segments are not allowed.", paramName);
                }
                segments[i] = Uri.EscapeDataString(segment);
            }
            return string.Join("/", segments);
        }

        internal static string ParseEnvironmentId(string? environment, string paramName)
        {
            if (string.IsNullOrEmpty(environment))
            {
                throw new ArgumentException("Environment is required.", paramName);
            }
            string envId = environment!.StartsWith("environments/", StringComparison.Ordinal)
                ? environment.Substring("environments/".Length)
                : environment;
            ValidateSinglePathSegment(envId, paramName);
            return envId;
        }

        private static string FormatEnvironmentId(string? environment, string paramName) =>
            Uri.EscapeDataString(ParseEnvironmentId(environment, paramName));

        private static string FormatFilePath(string path, string paramName) =>
            FormatSlashSeparatedPath(path.TrimStart('/'), paramName, "Path cannot be empty or only slashes.");

        private static string FormatApiVersion(string apiVersion, string paramName) =>
            FormatSlashSeparatedPath(apiVersion.Trim('/'), paramName, "API version cannot be empty.");

        private static bool IsGoogleApisHost(string host) =>
            host.Equals("googleapis.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".googleapis.com", StringComparison.OrdinalIgnoreCase);

        private static string ValidateUploadUrl(string uploadUrl, string baseUrl)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
            {
                throw new InvalidOperationException("Configured server URL is not a valid absolute URI.");
            }
            if (!Uri.TryCreate(uploadUrl, UriKind.Absolute, out var uploadUri) || !string.IsNullOrEmpty(uploadUri.UserInfo))
            {
                throw new InvalidOperationException("Upload handshake returned an invalid upload URL.");
            }

            bool isHttps = string.Equals(uploadUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            bool baseIsHttps = string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            bool baseIsHttp = string.Equals(baseUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
            bool isAllowedHttp = string.Equals(uploadUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && baseIsHttp;

            if (!isHttps && !isAllowedHttp)
            {
                throw new InvalidOperationException(
                    $"Upload handshake returned an upload URL with disallowed scheme '{uploadUri.Scheme}'.");
            }

            bool sameOrigin =
                string.Equals(uploadUri.Scheme, baseUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(uploadUri.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase) &&
                uploadUri.Port == baseUri.Port;
            bool allowedGoogleUploadHost =
                isHttps &&
                baseIsHttps &&
                uploadUri.IsDefaultPort &&
                baseUri.IsDefaultPort &&
                IsGoogleApisHost(baseUri.Host) &&
                IsGoogleApisHost(uploadUri.Host);

            if (!sameOrigin && !allowedGoogleUploadHost)
            {
                throw new InvalidOperationException(
                    $"Upload handshake returned an upload URL for an untrusted origin '{uploadUri.GetLeftPart(UriPartial.Authority)}'.");
            }

            return uploadUrl;
        }

        private async Task<UploadEnvironmentFileResponse> UploadCoreAsync(
            string environment,
            string path,
            Stream stream,
            long sizeBytes,
            UploadEnvironmentFileOptions? options,
            CancellationToken cancellationToken)
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (sizeBytes < 0)
            {
                throw new ArgumentException("Upload size must be nonnegative.", nameof(options));
            }

            TimeSpan? timeout = options?.Timeout ?? SDKConfiguration.Timeout;
            RequestTimeout.Validate(timeout, nameof(options));
            RetryConfig? retryConfig = options?.RetryConfig ?? SDKConfiguration.RetryConfig;

            string mimeType = options?.MimeType ?? InferMimeType(path);

            string envId = FormatEnvironmentId(environment, nameof(environment));
            string cleanPath = FormatFilePath(path, nameof(path));
            string apiVersion = FormatApiVersion(options?.ApiVersion ?? SDKConfiguration.ApiVersion ?? "v1beta", nameof(options));
            string baseUrl = SDKConfiguration.GetTemplatedServerUrl().TrimEnd('/');

            bool overwrite = options?.Overwrite ?? true;
            bool extract = options?.Extract ?? false;
            string queryString = $"?overwrite={overwrite.ToString().ToLowerInvariant()}&extract={extract.ToString().ToLowerInvariant()}";
            string handshakeUrl = $"{baseUrl}/upload/{apiVersion}/environments/{envId}/files/{cleanPath}{queryString}";

            var uploadUrl = await StartUploadAsync(
                handshakeUrl, baseUrl, sizeBytes, mimeType, retryConfig, timeout, cancellationToken).ConfigureAwait(false);
            const int chunkSize = 8 * 1024 * 1024;
            int bufferSize = (int)Math.Min(chunkSize, sizeBytes);
            var buffer = bufferSize == 0 ? Array.Empty<byte>() : new byte[bufferSize];
            long offset = 0;
            while (true)
            {
                int toRead = (int)Math.Min(buffer.Length, sizeBytes - offset);
                int bytesRead = 0;
                while (bytesRead < toRead)
                {
                    int read = await stream.ReadAsync(buffer, bytesRead, toRead - bytesRead, cancellationToken).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        throw new InvalidOperationException($"The upload stream ended after {offset + bytesRead} of {sizeBytes} bytes.");
                    }
                    bytesRead += read;
                }

                long nextOffset = offset + bytesRead;
                bool isFinal = nextOffset == sizeBytes;
                var result = await SendChunkAsync(
                    uploadUrl, buffer, bytesRead, offset, isFinal, timeout, cancellationToken).ConfigureAwait(false);
                if (result != null)
                {
                    return result;
                }
                offset = nextOffset;
            }
        }

        private async Task<string> StartUploadAsync(
            string handshakeUrl,
            string baseUrl,
            long sizeBytes,
            string mimeType,
            RetryConfig? retryConfig,
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            using var handshake = new FileExchange(HttpMethod.Put, handshakeUrl);
            using var requestTimeout = new RequestTimeout(timeout, cancellationToken);
            try
            {
                var requestHeaders = handshake.Request.Headers;
                requestHeaders.Add("user-agent", SDKConfiguration.UserAgent);
                requestHeaders.Add("Accept", "application/json");
                requestHeaders.Add("X-Goog-Upload-Protocol", "resumable");
                requestHeaders.Add("X-Goog-Upload-Command", "start");
                requestHeaders.Add("X-Goog-Upload-Header-Content-Length", sizeBytes.ToString(CultureInfo.InvariantCulture));
                requestHeaders.Add("X-Goog-Upload-Header-Content-Type", mimeType);

                await PrepareFileRequestAsync(handshake, baseUrl, "UploadEnvironmentFile", cancellationToken).ConfigureAwait(false);
                var response = await SendFileRequestAsync(handshake, requestTimeout, retryConfig, cancellationToken).ConfigureAwait(false);
                handshake.Response = response;
                if ((int)response.StatusCode >= 400)
                {
                    var errorBody = await requestTimeout.ReadAsync(token => ReadFileBodyAsync(handshake, token)).ConfigureAwait(false);
                    throw handshake.CreateApiException($"Upload handshake failed with status {(int)response.StatusCode}", errorBody);
                }

                var uploadUrl = response.Headers.TryGetValues("x-goog-upload-url", out var values) ? values.FirstOrDefault() : null;
                if (uploadUrl == null || uploadUrl.Length == 0)
                {
                    throw new InvalidOperationException("Failed to get upload URL from upload handshake response.");
                }
                return ValidateUploadUrl(uploadUrl, baseUrl);
            }
            catch
            {
                DisposeAfterFailure(handshake);
                throw;
            }
        }

        private async Task<UploadEnvironmentFileResponse?> SendChunkAsync(
            string uploadUrl,
            byte[] buffer,
            int bytesRead,
            long offset,
            bool isFinal,
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            using var chunk = new FileExchange(HttpMethod.Post, uploadUrl);
            using var requestTimeout = new RequestTimeout(timeout, cancellationToken);
            try
            {
                chunk.Request.Headers.Add("user-agent", SDKConfiguration.UserAgent);
                chunk.Request.Headers.Add("X-Goog-Upload-Command", isFinal ? "upload, finalize" : "upload");
                chunk.Request.Headers.Add("X-Goog-Upload-Offset", offset.ToString(CultureInfo.InvariantCulture));
                chunk.Request.Content = new ByteArrayContent(buffer, 0, bytesRead);

                var response = await requestTimeout.SendAsync(token => SDKConfiguration.Client.SendAsync(chunk.Request, token)).ConfigureAwait(false);
                chunk.Response = response;
                if ((int)response.StatusCode >= 400)
                {
                    var errorBody = await requestTimeout.ReadAsync(token => ReadFileBodyAsync(chunk, token)).ConfigureAwait(false);
                    throw chunk.CreateApiException($"Upload chunk failed with status {(int)response.StatusCode}", errorBody);
                }
                if (!isFinal)
                {
                    return null;
                }

                var body = await requestTimeout.ReadAsync(token => ReadFileBodyAsync(chunk, token)).ConfigureAwait(false);
                var result = new UploadEnvironmentFileResponse
                {
                    Files = ReadUploadMetadata(body, chunk),
                    HttpMeta = new HTTPMetadata { Request = chunk.Request, Response = response }
                };
                chunk.TransferOwnership();
                return result;
            }
            catch
            {
                DisposeAfterFailure(chunk);
                throw;
            }
        }

        /// <inheritdoc cref="IFiles.UploadAsync(string, string, string, UploadEnvironmentFileOptions?, CancellationToken)" />
        public async Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            string localFilePath,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (localFilePath == null) throw new ArgumentNullException(nameof(localFilePath));
            if (localFilePath.Length == 0) throw new ArgumentException("Local file path cannot be empty.", nameof(localFilePath));

            var fileInfo = new FileInfo(localFilePath);
            if (!fileInfo.Exists)
            {
                throw new FileNotFoundException($"Local file not found: {localFilePath}", localFilePath);
            }
            using var fileStream = System.IO.File.OpenRead(localFilePath);
            return await UploadCoreAsync(environment, path, fileStream, fileInfo.Length, options, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc cref="IFiles.UploadAsync(string, string, byte[], UploadEnvironmentFileOptions?, CancellationToken)" />
        public async Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            byte[] content,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (content == null) throw new ArgumentNullException(nameof(content));

            using var memoryStream = new MemoryStream(content);
            return await UploadCoreAsync(environment, path, memoryStream, content.LongLength, options, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc cref="IFiles.UploadAsync(string, string, Stream, UploadEnvironmentFileOptions?, CancellationToken)" />
        public async Task<UploadEnvironmentFileResponse> UploadAsync(
            string environment,
            string path,
            Stream stream,
            UploadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            long sizeBytes;
            if (options?.SizeBytes is long declaredSize)
            {
                sizeBytes = declaredSize;
            }
            else if (stream.CanSeek)
            {
                sizeBytes = stream.Length - stream.Position;
            }
            else
            {
                throw new ArgumentException("SizeBytes must be provided for non-seekable streams.", nameof(options));
            }

            return await UploadCoreAsync(environment, path, stream, sizeBytes, options, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc cref="IFiles.DownloadStreamAsync(string, string, DownloadEnvironmentFileOptions?, CancellationToken)" />
        public async Task<Stream> DownloadStreamAsync(
            string environment,
            string path,
            DownloadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (path == null) throw new ArgumentNullException(nameof(path));

            TimeSpan? timeout = options?.Timeout ?? SDKConfiguration.Timeout;
            RequestTimeout.Validate(timeout, nameof(options));
            RetryConfig? retryConfig = options?.RetryConfig ?? SDKConfiguration.RetryConfig;

            string envId = FormatEnvironmentId(environment, nameof(environment));
            string cleanPath = FormatFilePath(path, nameof(path));
            string resolvedApiVersion = FormatApiVersion(options?.ApiVersion ?? SDKConfiguration.ApiVersion ?? "v1beta", nameof(options));
            string baseUrl = SDKConfiguration.GetTemplatedServerUrl().TrimEnd('/');

            string url = $"{baseUrl}/{resolvedApiVersion}/environments/{envId}/files/{cleanPath}?alt=media";

            using var exchange = new FileExchange(HttpMethod.Get, url);
            var requestTimeout = new RequestTimeout(timeout, cancellationToken);
            try
            {
                exchange.Request.Headers.Add("user-agent", SDKConfiguration.UserAgent);
                exchange.Request.Headers.Add("Accept", "application/octet-stream");

                await PrepareFileRequestAsync(exchange, baseUrl, "DownloadEnvironmentFile", cancellationToken).ConfigureAwait(false);
                var response = await SendFileRequestAsync(exchange, requestTimeout, retryConfig, cancellationToken).ConfigureAwait(false);
                exchange.Response = response;
                if ((int)response.StatusCode >= 400)
                {
                    var errorBody = await requestTimeout.ReadAsync(token => ReadFileBodyAsync(exchange, token)).ConfigureAwait(false);
                    throw exchange.CreateApiException($"Download failed with status {(int)response.StatusCode}", errorBody);
                }

                var stream = await requestTimeout.ReadAsync(token => ReadDownloadStreamAsync(exchange, token)).ConfigureAwait(false);
                var result = new DownloadResponseStream(stream, exchange.Request, response, requestTimeout, timeout, cancellationToken);
                exchange.TransferOwnership();
                return result;
            }
            catch
            {
                requestTimeout.Dispose();
                DisposeAfterFailure(exchange);
                throw;
            }
        }

        private static async Task<Stream> ReadDownloadStreamAsync(FileExchange exchange, CancellationToken cancellationToken)
        {
#if NET8_0_OR_GREATER
            return await exchange.Response!.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
#else
            var acquisition = exchange.Response!.Content.ReadAsStreamAsync();
            try
            {
                return await Utilities.WhenCompletedOrCancelledAsync(acquisition, exchange, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // HttpContent can only close the result if the acquisition has completed when it disposes.
                _ = acquisition.ContinueWith(
                    static acquisition => DisposeAfterFailure(acquisition.Result),
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                throw;
            }
#endif
        }

        private sealed class DownloadResponseStream : Stream
        {
            private readonly Stream _stream;
            private readonly HttpRequestMessage _request;
            private HttpResponseMessage? _response;
            private readonly RequestTimeout _requestTimeout;
            private readonly CancellationToken _attemptToken;
            private readonly TimeSpan? _timeout;
            private readonly CancellationToken _cancellationToken;

            public DownloadResponseStream(
                Stream stream,
                HttpRequestMessage request,
                HttpResponseMessage response,
                RequestTimeout requestTimeout,
                TimeSpan? timeout,
                CancellationToken cancellationToken)
            {
                _stream = stream;
                _request = request;
                _response = response;
                _requestTimeout = requestTimeout;
                _attemptToken = requestTimeout.Token;
                _timeout = timeout;
                _cancellationToken = cancellationToken;
            }

            public override bool CanRead => _stream.CanRead;
            public override bool CanSeek => _stream.CanSeek;
            public override bool CanWrite => _stream.CanWrite;
            public override bool CanTimeout => _stream.CanTimeout;
            public override long Length => _stream.Length;
            public override long Position { get => _stream.Position; set => _stream.Position = value; }
            public override int ReadTimeout { get => _stream.ReadTimeout; set => _stream.ReadTimeout = value; }
            public override int WriteTimeout { get => _stream.WriteTimeout; set => _stream.WriteTimeout = value; }

            public override void Flush() => _stream.Flush();
            public override Task FlushAsync(CancellationToken cancellationToken) => _stream.FlushAsync(cancellationToken);
            public override long Seek(long offset, SeekOrigin origin) => _stream.Seek(offset, origin);
            public override void SetLength(long value) => _stream.SetLength(value);
            public override int Read(byte[] buffer, int offset, int count)
            {
                ThrowIfCancelled();
                return _stream.Read(buffer, offset, count);
            }

            public override int ReadByte()
            {
                ThrowIfCancelled();
                return _stream.ReadByte();
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
                WithDeadlineAsync(token => _stream.ReadAsync(buffer, offset, count, token), cancellationToken);
            public override void Write(byte[] buffer, int offset, int count) => _stream.Write(buffer, offset, count);
            public override void WriteByte(byte value) => _stream.WriteByte(value);
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
                _stream.WriteAsync(buffer, offset, count, cancellationToken);
            public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
                WithDeadlineAsync(async token =>
                {
                    await _stream.CopyToAsync(destination, bufferSize, token).ConfigureAwait(false);
                    return true;
                }, cancellationToken);

#if NET8_0_OR_GREATER
            public override int Read(Span<byte> buffer)
            {
                ThrowIfCancelled();
                return _stream.Read(buffer);
            }

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
                new(WithDeadlineAsync(token => _stream.ReadAsync(buffer, token).AsTask(), cancellationToken));
            public override void Write(ReadOnlySpan<byte> buffer) => _stream.Write(buffer);
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
                _stream.WriteAsync(buffer, cancellationToken);

            public override void CopyTo(Stream destination, int bufferSize)
            {
                ThrowIfCancelled();
                _stream.CopyTo(destination, bufferSize);
            }
#endif

            // The attempt token links the caller's token and the deadline, so it stands for the deadline whenever the
            // caller's token is not cancelled. Synchronous reads cannot observe it once started.
            private void ThrowIfCancelled()
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (_attemptToken.IsCancellationRequested)
                {
                    throw RequestTimeout.CreateTimeoutException(_timeout!.Value, new OperationCanceledException(_attemptToken));
                }
            }

            private async Task<T> WithDeadlineAsync<T>(Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken)
            {
                using var linked = cancellationToken.CanBeCanceled && cancellationToken != _attemptToken
                    ? CancellationTokenSource.CreateLinkedTokenSource(_attemptToken, cancellationToken)
                    : null;
                try
                {
                    return await read(linked?.Token ?? _attemptToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException e) when (RequestTimeout.IsTimeout(e, _attemptToken, _cancellationToken, cancellationToken))
                {
                    throw RequestTimeout.CreateTimeoutException(_timeout!.Value, e);
                }
                catch (OperationCanceledException e) when (RequestTimeout.IsCancelledBy(e, _cancellationToken))
                {
                    throw new OperationCanceledException(e.Message, e, _cancellationToken);
                }
                catch (OperationCanceledException e) when (RequestTimeout.IsCancelledBy(e, cancellationToken))
                {
                    throw new OperationCanceledException(e.Message, e, cancellationToken);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && Interlocked.Exchange(ref _response, null) is HttpResponseMessage response)
                {
                    _requestTimeout.Dispose();
                    try
                    {
                        _stream.Dispose();
                    }
                    catch
                    {
                        DisposeAfterFailure(response);
                        DisposeAfterFailure(_request);
                        throw;
                    }
                    DisposeMessages(_request, response);
                }
                base.Dispose(disposing);
            }
        }

        /// <inheritdoc cref="IFiles.DownloadAsync(string, string, DownloadEnvironmentFileOptions?, CancellationToken)" />
        public async Task<byte[]> DownloadAsync(
            string environment,
            string path,
            DownloadEnvironmentFileOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            using var stream = await DownloadStreamAsync(environment, path, options, cancellationToken).ConfigureAwait(false);
            try
            {
                using var destination = new MemoryStream();
                await stream.CopyToAsync(destination, 81920, cancellationToken).ConfigureAwait(false);
                return destination.ToArray();
            }
            catch
            {
                DisposeAfterFailure(stream);
                throw;
            }
        }
    }
}

namespace Google.GenAI.Interactions.Models.Requests
{
    using global::Google.GenAI.Interactions.Utils.Retries;
    using global::System;

    /// <summary>
    /// Optional parameters of the <c>UploadAsync</c> methods.
    /// </summary>
    public partial class UploadEnvironmentFileOptions
    {
        /// <summary>
        /// API version for request routing.
        /// </summary>
        public string? ApiVersion { get; set; }

        /// <summary>
        /// The MIME type of the file. If not provided, inferred from the file extension or defaults to application/octet-stream.
        /// </summary>
        public string? MimeType { get; set; }

        /// <summary>
        /// Whether to overwrite existing files. Defaults to true when null.
        /// </summary>
        public bool? Overwrite { get; set; }

        /// <summary>
        /// If true and uploading a zip or tar archive, extracts the archive contents into the destination directory. Defaults to false when null.
        /// </summary>
        public bool? Extract { get; set; }

        /// <summary>
        /// Content length in bytes for stream uploads. Inferred automatically for seekable streams, byte arrays, and local files.
        /// </summary>
        public long? SizeBytes { get; set; }

        /// <summary>
        /// The retry configuration to use for the upload handshake request. Chunk uploads are sent once per chunk.
        /// </summary>
        public RetryConfig? RetryConfig { get; set; }

        /// <summary>
        /// The deadline of each upload request attempt (handshake and each chunk). Null uses the SDK timeout; Timeout.InfiniteTimeSpan disables the deadline.
        /// </summary>
        public TimeSpan? Timeout { get; set; }
    }

    /// <summary>
    /// Optional parameters of the <c>DownloadAsync</c> and <c>DownloadStreamAsync</c> methods.
    /// </summary>
    public partial class DownloadEnvironmentFileOptions
    {
        /// <summary>
        /// API version for request routing.
        /// </summary>
        public string? ApiVersion { get; set; }

        /// <summary>
        /// The retry configuration to use for the download request.
        /// </summary>
        public RetryConfig? RetryConfig { get; set; }

        /// <summary>
        /// The deadline of each attempt, covering the download request and reading the returned stream. Null uses the SDK timeout; Timeout.InfiniteTimeSpan disables the deadline.
        /// </summary>
        public TimeSpan? Timeout { get; set; }
    }
}
