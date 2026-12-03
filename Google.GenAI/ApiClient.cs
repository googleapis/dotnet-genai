/*
 * Copyright 2025 Google LLC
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

using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

using Google.Apis.Auth.OAuth2;
using Google.GenAI.Types;

namespace Google.GenAI
{
  /// <summary>
  /// Abstract base class for an API client which issues HTTP requests to the GenAI APIs.
  /// </summary>
  public abstract class ApiClient : IDisposable, IAsyncDisposable
  {
    private static readonly string SdkVersion = GetSdkVersion();
    internal static string GoogleAiApiDefaultVersion { get; set; } = "v1";

    internal const string ApiVersionPlaceholder = "{api_version}";

    private static readonly HashSet<string> MultiRegionalLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "us",
        "eu"
    };

    // Default HTTP retry configuration. Keep aligned with _api_client.py in the Python SDK.
    internal const int DefaultRetryAttempts = 5;  // Including the initial call.
    internal const double DefaultRetryInitialDelay = 1.0;  // Seconds.
    internal const double DefaultRetryMaxDelay = 60.0;  // Seconds.
    internal const double DefaultRetryExpBase = 2.0;
    internal const double DefaultRetryJitter = 1.0;  // Seconds.

    private static readonly IReadOnlyList<int> DefaultRetryHttpStatusCodes = new List<int>
    {
        408,
        429,
        500,
        502,
        503,
        504,
        529,
    };

#if NET
    private static Random RetryRandom => Random.Shared;
#else
    // Random.Shared is net6.0+, and Random is not thread-safe.
    private static readonly ThreadLocal<Random> ThreadLocalRetryRandom =
        new ThreadLocal<Random>(() => new Random());

    private static Random RetryRandom => ThreadLocalRetryRandom.Value!;
#endif

    /// <summary>
    /// Sends an HTTP request, retrying according to <paramref name="retryOptions"/>. A null
    /// value means a single attempt. <paramref name="requestFactory"/> builds a fresh message
    /// per attempt, since an HttpRequestMessage cannot be sent twice.
    /// </summary>
    /// <param name="attemptTimeout">
    /// Deadline for each attempt (like <c>HttpClient.Timeout</c>), or null for none. An attempt
    /// that times out is retried like any other transport failure; a cancellation of
    /// <paramref name="cancellationToken"/> is not.
    /// </param>
    /// <returns>
    /// The response, and the timeout source of the attempt that produced it (null if
    /// <paramref name="attemptTimeout"/> is null). The caller owns the source: it keeps the
    /// deadline running for later reads of a streamed body, and must dispose it.
    /// </returns>
    protected async Task<(HttpResponseMessage Response, CancellationTokenSource? AttemptTimeout)>
        SendWithRetryAsync(
            Func<Task<HttpRequestMessage>> requestFactory,
            HttpCompletionOption completionOption,
            Types.HttpRetryOptions? retryOptions,
            TimeSpan? attemptTimeout,
            CancellationToken cancellationToken)
    {
      int attempts;
      if (retryOptions == null)
      {
        attempts = 1;
      }
      else
      {
        attempts = retryOptions.Attempts ?? DefaultRetryAttempts;
        if (attempts < 1)
        {
          attempts = 1;
        }
      }

      IReadOnlyList<int> retryableCodes = DefaultRetryHttpStatusCodes;
      if (retryOptions?.HttpStatusCodes != null && retryOptions.HttpStatusCodes.Count > 0)
      {
        retryableCodes = retryOptions.HttpStatusCodes;
      }

      for (int attempt = 1; ; attempt++)
      {
        HttpRequestMessage request = await requestFactory();
        HttpResponseMessage? response = null;
        Exception? transportFailure = null;
        // Each attempt gets its own deadline, linked to the caller's token.
        CancellationTokenSource? attemptCts = CreateTimeoutCancellationTokenSource(
            attemptTimeout, cancellationToken, out CancellationToken attemptToken);
        try
        {
          response = await HttpClient.SendAsync(request, completionOption, attemptToken);
        }
        catch (Exception e) when (IsRetryableTransportFailure(e, cancellationToken))
        {
          transportFailure = e;
        }
        catch
        {
          attemptCts?.Dispose();
          throw;
        }

        if (attempt >= attempts)
        {
          if (transportFailure != null)
          {
            attemptCts?.Dispose();
            throw transportFailure;
          }
          return (response!, attemptCts);
        }

        if (transportFailure == null &&
            (response!.IsSuccessStatusCode || !retryableCodes.Contains((int)response.StatusCode)))
        {
          return (response, attemptCts);
        }

        attemptCts?.Dispose();
        response?.Dispose();

        await Task.Delay(ComputeRetryDelay(attempt, retryOptions!), cancellationToken)
            .ConfigureAwait(false);
      }
    }

    /// <summary>
    /// Reports whether a failed send is worth repeating. A caller cancellation is not; a
    /// per-attempt timeout (an OperationCanceledException while the caller's token is still
    /// live) is.
    /// </summary>
    private static bool IsRetryableTransportFailure(Exception e, CancellationToken cancellationToken)
    {
      if (cancellationToken.IsCancellationRequested)
      {
        return false;
      }
      return e is HttpRequestException || e is OperationCanceledException;
    }

    /// <summary>
    /// Returns a source that cancels after <paramref name="timeout"/> or when
    /// <paramref name="cancellationToken"/> is cancelled, or null (with
    /// <paramref name="effectiveToken"/> = <paramref name="cancellationToken"/>) if
    /// <paramref name="timeout"/> is null.
    /// </summary>
    internal static CancellationTokenSource? CreateTimeoutCancellationTokenSource(
        TimeSpan? timeout, CancellationToken cancellationToken, out CancellationToken effectiveToken)
    {
      if (timeout.HasValue)
      {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout.Value);
        effectiveToken = cts.Token;
        return cts;
      }
      effectiveToken = cancellationToken;
      return null;
    }

    /// <summary>
    /// Returns how long to wait before the attempt following <paramref name="attempt"/>, as
    /// <c>min(initialDelay * expBase^(attempt-1) + U(0, jitter), maxDelay)</c>.
    /// </summary>
    internal static TimeSpan ComputeRetryDelay(int attempt, Types.HttpRetryOptions retryOptions)
    {
      double initialDelay = retryOptions.InitialDelay ?? DefaultRetryInitialDelay;
      double maxDelay = retryOptions.MaxDelay ?? DefaultRetryMaxDelay;
      double expBase = retryOptions.ExpBase ?? DefaultRetryExpBase;
      double jitter = retryOptions.Jitter ?? DefaultRetryJitter;

      double seconds = (initialDelay * Math.Pow(expBase, attempt - 1))
          + (RetryRandom.NextDouble() * jitter);
      // Math.Clamp is not available on netstandard2.0.
      seconds = Math.Min(seconds, maxDelay);
      seconds = Math.Max(seconds, 0.0);
      return TimeSpan.FromSeconds(seconds);
    }

    private HttpClient? _httpClient;
    private readonly object _httpClientLock = new object();

    protected internal HttpClient HttpClient
    {
        get
        {
            if (_httpClient == null)
            {
                lock (_httpClientLock)
                {
                    if (Interlocked.CompareExchange(ref _disposed, 0, 0) != 0)
                    {
                        throw new ObjectDisposedException(nameof(ApiClient));
                    }
                    _httpClient ??= CreateHttpClient(this.HttpOptions, this.ClientOptions);
                }
            }
            return _httpClient;
        }
    }

    public string? ApiKey { get; }

    public string? Project { get; }
    public string? Location { get; }
    public ICredential? Credentials { get; }

    public string? CustomBaseUrl { get; }

    public HttpOptions HttpOptions { get; protected set; }
    public Google.GenAI.Types.ClientOptions ClientOptions { get; protected set; }
    public bool VertexAI { get; }

    private int _disposed = 0;

    /// <summary>
    /// Constructs an ApiClient.
    /// </summary>
    protected ApiClient(
        bool? enterprise = null,
        bool? vertexAI = null,
        string? apiKey = null,
        string? project = null,
        string? location = null,
        ICredential? credentials = null,
        HttpOptions? customHttpOptions = null,
        Google.GenAI.Types.ClientOptions? clientOptions = null)
    {
      if (enterprise.HasValue && vertexAI.HasValue && enterprise.Value != vertexAI.Value)
      {
        throw new ArgumentException("enterprise and vertexAI flags have conflicting values, please set enterprise value only.");
      }

      bool? resolvedCloudFlag = null;

      if (enterprise.HasValue)
      {
        resolvedCloudFlag = enterprise.Value;
      }

      if (!resolvedCloudFlag.HasValue && vertexAI.HasValue)
      {
        resolvedCloudFlag = vertexAI.Value;
      }

      string? enterpriseEnv = System.Environment.GetEnvironmentVariable("GOOGLE_GENAI_USE_ENTERPRISE");
      string? vertexAIEnv = System.Environment.GetEnvironmentVariable("GOOGLE_GENAI_USE_VERTEXAI");

      if (!resolvedCloudFlag.HasValue && enterpriseEnv != null && vertexAIEnv != null)
      {
        System.Diagnostics.Trace.TraceWarning("Warning: Both GOOGLE_GENAI_USE_ENTERPRISE and GOOGLE_GENAI_USE_VERTEXAI are set. The value of GOOGLE_GENAI_USE_ENTERPRISE will be used.");
      }

      if (!resolvedCloudFlag.HasValue && enterpriseEnv != null)
      {
        resolvedCloudFlag = enterpriseEnv.ToLower() == "true";
      }

      if (!resolvedCloudFlag.HasValue && vertexAIEnv != null)
      {
        resolvedCloudFlag = vertexAIEnv.ToLower() == "true";
      }

      this.VertexAI = resolvedCloudFlag ?? false;

      var envProject = System.Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT");
      var envLocation = System.Environment.GetEnvironmentVariable("GOOGLE_CLOUD_LOCATION");

      var googleApiKeyEnv = System.Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
      var geminiApiKeyEnv = System.Environment.GetEnvironmentVariable("GEMINI_API_KEY");
      string? envApiKey = null;

      if (googleApiKeyEnv != null && geminiApiKeyEnv != null)
      {
        System.Diagnostics.Trace.TraceWarning("Both GOOGLE_API_KEY and GEMINI_API_KEY are set. Using GOOGLE_API_KEY.");
        envApiKey = googleApiKeyEnv;
      }
      else
      {
        envApiKey = googleApiKeyEnv ?? geminiApiKeyEnv;
      }

      this.Project = project ?? envProject;
      this.Location = location ?? envLocation;
      this.ApiKey = apiKey ?? envApiKey;
      this.Credentials = credentials;
      this.CustomBaseUrl = customHttpOptions?.BaseUrl;

      // Validate explicitly set initializer values.
      if (customHttpOptions?.BaseUrlResourceScope != null && string.IsNullOrEmpty(customHttpOptions?.BaseUrl))
      {
        throw new ArgumentException(
            "base_url must be set when base_url_resource_scope is set.");
      }

      if ((project != null || location != null) && apiKey != null && !this.VertexAI)
      {
        throw new ArgumentException(
            "Project/location and API key are mutually exclusive in the client initializer.");
      }
      else if (credentials != null && apiKey != null)
      {
        throw new ArgumentException(
            "Credentials and API key are mutually exclusive in the client initializer.");
      }

      if (this.VertexAI)
      {
        bool explicitApiKeyAndProject = apiKey != null && (project != null || location != null);

        if (!explicitApiKeyAndProject)
        {
          if (credentials != null && !string.IsNullOrEmpty(envApiKey))
          {
            this.ApiKey = null;
          }
          else if ((!string.IsNullOrEmpty(envLocation) || !string.IsNullOrEmpty(envProject)) && !string.IsNullOrEmpty(apiKey))
          {
            this.Project = null;
            this.Location = null;
          }
          else if ((!string.IsNullOrEmpty(project) || !string.IsNullOrEmpty(location)) && !string.IsNullOrEmpty(envApiKey))
          {
            this.ApiKey = null;
          }
          else if ((!string.IsNullOrEmpty(envLocation) || !string.IsNullOrEmpty(envProject)) && !string.IsNullOrEmpty(envApiKey))
          {
            this.ApiKey = null;
          }
        }

        if (string.IsNullOrEmpty(this.Location) && string.IsNullOrEmpty(this.ApiKey))
        {
          if (this.CustomBaseUrl == null || this.CustomBaseUrl.EndsWith(".googleapis.com"))
          {
            this.Location = "global";
          }
        }

        bool hasSufficientAuth = (!string.IsNullOrEmpty(this.Project) && !string.IsNullOrEmpty(this.Location)) || !string.IsNullOrEmpty(this.ApiKey);

        if (!hasSufficientAuth && this.CustomBaseUrl == null)
        {
          throw new ArgumentException("Project or API key must be set when using the Vertex AI API.");
        }

        bool hasSufficientAuthParams = (project != null && location != null) || apiKey != null;
        if (this.CustomBaseUrl != null && !this.CustomBaseUrl.EndsWith(".googleapis.com") && !hasSufficientAuthParams)
        {
          this.Project = null;
          this.Location = null;
          this.ApiKey = null;
        }

        if (!string.IsNullOrEmpty(this.Project) && !string.IsNullOrEmpty(this.Location) && string.IsNullOrEmpty(this.ApiKey))
        {
          this.Credentials ??= GetDefaultCredentials();
        }
      }
      else
      {
        this.Project = null;
        this.Location = null;
        this.Credentials = null;

        if (string.IsNullOrEmpty(this.ApiKey))
        {
          throw new ArgumentException(
              "API key must either be provided or set in the environment variable GEMINI_API_KEY.");
        }
      }

      this.HttpOptions = GetDefaultHttpOptions(this.VertexAI, this.Location);

      if (customHttpOptions != null)
      {
        this.HttpOptions = MergeHttpOptions(customHttpOptions);
      }

      // Must be assigned before anything reads this.HttpClient, whose getter caches
      // the client and consults ClientOptions.HttpClientFactory.
      this.ClientOptions = clientOptions ?? new Google.GenAI.Types.ClientOptions();
    }

    private static HttpClient CreateHttpClient(
        HttpOptions httpOptions, Google.GenAI.Types.ClientOptions? clientOptions = null
    )
    {
      HttpClient client = null;
      if (clientOptions != null)
      {
        client = clientOptions.HttpClientFactory?.Invoke();
      }
      // If no factory was provided, create a default client with no timeout of its
      // own, matching the other SDKs (the server bounds requests: 10 min unary,
      // 20 min streaming). HttpClient.Timeout is fixed after the first request, so
      // it can't be changed per request; an explicit HttpOptions.Timeout is
      // enforced per request via GetEffectiveTimeout() + a CancellationToken.
      if (client == null)
      {
        client = new HttpClient
        {
          Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };
      }
      return client;
    }

    /// <summary>
    /// Returns the timeout to enforce for a request, or null to rely on the
    /// HttpClient's own Timeout.
    /// </summary>
    /// <remarks>
    /// An explicit (per-request, else client-level) <c>HttpOptions.Timeout</c> wins.
    /// Otherwise there is no SDK timeout: the SDK-created HttpClient has none, and a
    /// user-supplied HttpClient (from <c>ClientOptions.HttpClientFactory</c>) keeps
    /// its own Timeout.
    /// </remarks>
    internal TimeSpan? GetEffectiveTimeout(HttpOptions? requestHttpOptions)
    {
      int? timeoutMs = requestHttpOptions?.Timeout ?? this.HttpOptions.Timeout;
      return timeoutMs.HasValue ? TimeSpan.FromMilliseconds(timeoutMs.Value) : null;
    }

    /// <summary>
    /// Sends an HTTP request given the HTTP method, path, and request JSON string.
    /// </summary>
    public abstract Task<ApiResponse> RequestAsync(
        HttpMethod httpMethod, string path, string requestJson, HttpOptions? requestHttpOptions,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an HTTP request with binary content.
    /// </summary>
    internal abstract Task<ApiResponse> RequestAsync(
        HttpMethod httpMethod, string path, byte[] requestBytes, HttpOptions? requestHttpOptions,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an HTTP request for streaming responses that return Server-Sent Events.
    /// </summary>
    /// <param name="httpMethod">The HTTP method to use.</param>
    /// <param name="path">The API path.</param>
    /// <param name="requestJson">The request body as JSON string.</param>
    /// <param name="requestHttpOptions">Optional HTTP options.</param>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>An async enumerable of ApiResponse chunks.</returns>
    public abstract IAsyncEnumerable<ApiResponse> RequestStreamAsync(
        HttpMethod httpMethod,
        string path,
        string requestJson,
        HttpOptions? requestHttpOptions,
        [EnumeratorCancellation] CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the library version string.
    /// </summary>
    internal static string GetLibraryVersion()
    {
      string libraryLabel = $"google-genai-sdk/{SdkVersion}";
      // Using RuntimeInformation for .NET version
      string languageLabel = $"gl-dotnet/{8.0}";
      return $"{libraryLabel} {languageLabel}";
    }

    /// <summary>
    /// Merges the given HttpOptions with the client's current HttpOptions.
    /// </summary>
    /// <param name="optionsToApply">The HttpOptions to apply.</param>
    /// <returns>A new HttpOptions instance with merged values.</returns>
    protected HttpOptions MergeHttpOptions(HttpOptions? optionsToApply)
    {
      if (optionsToApply is null)
      {
        return this.HttpOptions with { };
      }

      var mergedOptions = this.HttpOptions with { };

      if (!string.IsNullOrEmpty(optionsToApply?.BaseUrl))
      {
        mergedOptions.BaseUrl = optionsToApply?.BaseUrl;
      }
      if (optionsToApply?.ApiVersion != null)
      {
        mergedOptions.ApiVersion = optionsToApply?.ApiVersion;
      }
      if (optionsToApply?.Timeout != null)
      {
        mergedOptions.Timeout = optionsToApply?.Timeout;
      }
      if (optionsToApply?.BaseUrlResourceScope != null)
      {
        mergedOptions.BaseUrlResourceScope = optionsToApply?.BaseUrlResourceScope;
      }
      if (optionsToApply?.RetryOptions != null)
      {
        mergedOptions.RetryOptions = optionsToApply?.RetryOptions;
      }

      var currentHeaders = this.HttpOptions.Headers ?? new Dictionary<string, string>();
      var newHeaders = optionsToApply?.Headers ?? new Dictionary<string, string>();

      var headersBuilder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

      foreach (var header in currentHeaders)
      {
        headersBuilder[header.Key] = header.Value;
      }
      if (optionsToApply?.Timeout != null)
      {
        headersBuilder["X-Server-Timeout"] =
            ((int)Math.Ceiling(optionsToApply.Timeout.Value / 1000.0))
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
      }
      foreach (var header in newHeaders)
      {
        if (string.Equals(header.Key, "User-Agent", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(header.Key, "x-goog-api-client", StringComparison.OrdinalIgnoreCase))
        {
          if (headersBuilder.TryGetValue(header.Key, out var existingValue))
          {
            headersBuilder[header.Key] = $"{existingValue} {header.Value}";
          }
          else
          {
            headersBuilder[header.Key] = header.Value;
          }
        }
        else
        {
          headersBuilder[header.Key] = header.Value;
        }
      }
      mergedOptions.Headers = headersBuilder;

      return mergedOptions;
    }

    /// <summary>
    /// Substitutes <c>{api_version}</c> in a path template such as
    /// <c>upload/{api_version}/files</c>.
    /// </summary>
    /// <remarks>
    /// When <paramref name="apiVersion"/> is null or empty, the placeholder segment is omitted
    /// without leaving a double slash (e.g. <c>upload/files</c>).
    /// </remarks>
    internal static string ResolveApiVersionInPath(string path, string? apiVersion)
    {
      if (!string.IsNullOrEmpty(apiVersion))
      {
        return path.Replace(ApiVersionPlaceholder, apiVersion);
      }
      return path
          .Replace($"{ApiVersionPlaceholder}/", string.Empty)
          .Replace($"/{ApiVersionPlaceholder}", string.Empty)
          .Replace(ApiVersionPlaceholder, string.Empty);
    }

    internal static HttpOptions GetDefaultHttpOptions(bool vertexAI, string? location)
    {

      var defaultHttpOptions = new HttpOptions
      {
        Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
          { "Content-Type", "application/json" },
          { "User-Agent", GetLibraryVersion() },
          { "x-goog-api-client", GetLibraryVersion() }
        },
      };

      string? envApiVersion = System.Environment.GetEnvironmentVariable("GOOGLE_GENAI_API_VERSION");
      if (vertexAI)
      {
        if (string.IsNullOrEmpty(location) || location!.Equals("global", StringComparison.OrdinalIgnoreCase))
        {
          defaultHttpOptions.BaseUrl = "https://aiplatform.googleapis.com";
        }
        else if (MultiRegionalLocations.Contains(location!))
        {
          defaultHttpOptions.BaseUrl = $"https://aiplatform.{location}.rep.googleapis.com";
        }
        else
        {
          defaultHttpOptions.BaseUrl = $"https://{location}-aiplatform.googleapis.com";
        }
        defaultHttpOptions.ApiVersion = string.IsNullOrEmpty(envApiVersion) || envApiVersion == "beta"
            ? "v1beta1"
            : envApiVersion;
      }
      else
      {
        defaultHttpOptions.BaseUrl = "https://generativelanguage.googleapis.com";
        defaultHttpOptions.ApiVersion = string.IsNullOrEmpty(envApiVersion)
            ? GoogleAiApiDefaultVersion
            : envApiVersion == "beta" ? "v1beta" : envApiVersion;
      }
      return defaultHttpOptions;
    }

    private GoogleCredential GetDefaultCredentials()
    {
      try
      {
        var credentialTask = GoogleCredential.GetApplicationDefaultAsync();
        GoogleCredential credential = credentialTask.GetAwaiter().GetResult();

        if (credential.IsCreateScopedRequired)
        {
          credential = credential.CreateScoped("https://www.googleapis.com/auth/cloud-platform");
        }
        return credential;
      }
      catch (Exception e)
      {
        throw new ArgumentException(
            "Failed to get application default credentials. Please ensure credentials are set up correctly (e.g., via gcloud auth application-default login) or provide them explicitly.",
            e);
      }
    }

    public void Dispose()
    {
      Dispose(true);
      GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
      if (Interlocked.CompareExchange(ref _disposed, 1, 0) != 0)
      {
        return;
      }
      if (disposing)
      {
        _httpClient?.Dispose();
      }
    }

    /// <summary>
    /// Asynchronously disposes the client and its underlying resources.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that represents the asynchronous dispose operation.</returns>
    public virtual ValueTask DisposeAsync()
    {
      Dispose();
#if NETSTANDARD2_0_OR_GREATER
      return new ValueTask(Task.CompletedTask);
#else
        return ValueTask.CompletedTask;
#endif
    }

    private static string GetSdkVersion()
    {
      // This reads AssemblyInformationalVersionAttribute from the assembly,
      // which is generated during build from the <Version> property.
      // Google.GenAI.csproj imports ReleaseVersion.xml to set <Version>,
      // so this effectively reads the version from ReleaseVersion.xml.
      return typeof(ApiClient)
          .Assembly
          .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
          ?.InformationalVersion ?? "";
    }
  }
}