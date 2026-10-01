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

using Google.Apis.Auth.OAuth2;

using Google.GenAI.Interactions;
using Google.GenAI.Interactions.Utils.Retries;

namespace Google.GenAI
{
  /// <summary>
  /// Client for making synchronous requests.
  /// Using this client to make a request to Gemini Developer API or Vertex AI API.
  /// </summary>
  public sealed class Client : IDisposable, IAsyncDisposable
  {
    private static string? geminiBaseUrl = null;
    private static string? vertexBaseUrl = null;
    internal readonly ApiClient _apiClient;
    public Live Live { get; }
    public Models Models { get; }
    public Tunings Tunings { get; }
    public Caches Caches { get; }
    public Batches Batches { get; }
    public Operations Operations { get; }
    public Files Files { get; }
    public Tokens Tokens { get; }

    /// <summary>
    /// The interactions service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Interactions API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public IInteractions Interactions
    {
      get => GetInteractionsClient().Interactions;
    }

    /// <summary>
    /// The webhooks service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Webhooks API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public IWebhooks Webhooks
    {
      get => GetInteractionsClient().Webhooks;
    }

    /// <summary>
    /// The agents service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Agents API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public IAgents Agents
    {
      get => GetInteractionsClient().Agents;
    }

    /// <summary>
    /// The environments service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Environments API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public IEnvironments Environments
    {
      get => GetInteractionsClient().Environments;
    }

    /// <summary>
    /// The triggers service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Triggers API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public ITriggers Triggers
    {
      get => GetInteractionsClient().Triggers;
    }

    /// <summary>
    /// The voices service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Voices API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public IVoices Voices
    {
      get => GetInteractionsClient().Voices;
    }

    /// <summary>
    /// The credentials service.
    /// </summary>
    /// <remarks>
    /// <b>WARNING: EXPERIMENTAL PREVIEW</b><br/>
    /// The Credentials API is an experimental preview. While high-level method signatures
    /// are intended to remain stable, underlying serialization models and converters may change
    /// in upcoming releases.<br/>
    /// Tracking issue: <see href="https://github.com/googleapis/dotnet-genai/issues/159"/>
    /// </remarks>
    public ICredentials Credentials
    {
      get => GetInteractionsClient().Credentials;
    }

    private readonly object _interactionsLock = new object();
    private int _disposed = 0;

    /// <summary>
    /// Constructs a Client instance with the given parameters.
    /// </summary>
    /// <param name="enterprise">Optional Boolean for whether to use Gemini platform APIs.
    /// If neither is specified here nor in the environment variable, defaults to false.
    /// If both enterprise and vertexAI are set, and they have different values, an ArgumentException will be thrown.</param>
    /// <param name="vertexAI">Optional Boolean for whether to use Vertex AI APIs (now Gemini platform). If not specified
    /// here nor in the environment variable, defaults to false.
    /// NOTE: Use enterprise parameter from now on. enterprise parameter takes precedence over this flag.
    /// If both enterprise and vertexAI are set, and they have different values, an ArgumentException will be thrown.</param>
    /// <param name="apiKey">Optional String for the <a
    /// href="https://ai.google.dev/gemini-api/docs/api-key">API key</a>. Gemini API only.</param>
    /// <param name="credential">Optional <see cref="Google.Apis.Auth.OAuth2.GoogleCredential"/>.
    /// Vertex AI only.</param> <param name="project">Optional String for the project ID. Vertex AI
    /// APIs only. Find your <a
    /// href="https://cloud.google.com/resource-manager/docs/creating-managing-projects#identifying_projects">project
    /// ID</a>.</param> <param name="location">Optional String for the <a
    /// href="https://cloud.google.com/vertex-ai/generative-ai/docs/learn/locations">location</a>.
    /// Vertex AI APIs only.</param>
    /// <param name="httpOptions">Optional <see cref="Google.GenAI.Types.HttpOptions"/> for sending
    /// HTTP requests.</param> <exception cref="System.ArgumentException">Thrown if the
    /// project/location and API key are set together.</exception>
    /// <param name="clientOptions">Optional <see cref="Google.GenAI.Types.ClientOptions"/> for
    /// configuring the client.</param>
    public Client(bool? enterprise = null, bool? vertexAI = null, string? apiKey = null, ICredential? credential = null,
                  string? project = null, string? location = null,
                  Types.HttpOptions? httpOptions = null,
                  Types.ClientOptions? clientOptions = null)
    {
      httpOptions ??= new();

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

      bool useCloudPlatform = resolvedCloudFlag ?? false;

      string projectEnv = Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT");
      string locationEnv = Environment.GetEnvironmentVariable("GOOGLE_CLOUD_LOCATION");

      string googleApiKeyEnv = Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
      string geminiApiKeyEnv = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
      // Resolve silently here, ApiClient will warn if both are set.
      string? resolvedApiKeyEnv = googleApiKeyEnv ?? geminiApiKeyEnv;

      if ((project != null || location != null) && !useCloudPlatform)
      {
        if (string.IsNullOrEmpty(resolvedApiKeyEnv) && string.IsNullOrEmpty(apiKey)) {
          throw new ArgumentException(
              "project/location is present, but neither enterprise nor vertexAI is set to true. project/location can only be used for a cloud platform. Please set enterprise to be true.");
        }
      }

      httpOptions.BaseUrl ??= inferBaseUrl(useCloudPlatform);

      _apiClient = new HttpApiClient(enterprise, vertexAI, apiKey, project, location, credential, httpOptions, clientOptions);
      Live = new Live(_apiClient);
      Models = new Models(_apiClient);
      Tunings = new Tunings(_apiClient);
      Caches = new Caches(_apiClient);
      Batches = new Batches(_apiClient);
      Operations = new Operations(_apiClient);
      Files = new Files(_apiClient);
      Tokens = new Tokens(_apiClient);
    }

    private volatile Google.GenAI.Interactions.GenAI? _interactionsClient;
    private static int _interactionsWarned = 0;

    internal Google.GenAI.Interactions.GenAI GetInteractionsClient()
    {
      if (System.Threading.Interlocked.Exchange(ref _interactionsWarned, 1) == 0)
      {
        System.Diagnostics.Trace.TraceWarning(
            "Google.GenAI: Interactions API is an experimental preview. " +
            "Underlying models and converters may change in upcoming releases. " +
            "See https://github.com/googleapis/dotnet-genai/issues/159");
      }

      if (_interactionsClient == null)
      {
        lock (_interactionsLock)
        {
          _interactionsClient ??= CreateInteractionsClient();
        }
      }
      return _interactionsClient;
    }

    private static readonly char[] InvalidVertexPathSegmentChars = { '/', '\\', '?', '#', '%' };

    private static void ValidateVertexPathSegment(string value, string paramName)
    {
      if (string.IsNullOrWhiteSpace(value) ||
          value == "." ||
          value == ".." ||
          value.IndexOfAny(InvalidVertexPathSegmentChars) >= 0 ||
          value.Any(char.IsControl))
      {
        throw new ArgumentException(
            $"Invalid {paramName}: must be a non-blank single path segment without control characters, '/', '\\', '?', '#', '%', '.', or '..'.",
            paramName);
      }
    }

    private Google.GenAI.Interactions.GenAI CreateInteractionsClient()
    {
      string? apiVersion = _apiClient.HttpOptions.ApiVersion;
      string? unescapedApiVersionPrefix = null;
      if (_apiClient.VertexAI && !string.IsNullOrEmpty(_apiClient.Project) && !string.IsNullOrEmpty(_apiClient.Location))
      {
        ValidateVertexPathSegment(_apiClient.Project!, "project");
        ValidateVertexPathSegment(_apiClient.Location!, "location");
        string? trimmedApiVersion = apiVersion?.Trim('/');
        apiVersion = string.IsNullOrEmpty(trimmedApiVersion)
            ? $"projects/{_apiClient.Project}/locations/{_apiClient.Location}"
            : $"{trimmedApiVersion}/projects/{_apiClient.Project}/locations/{_apiClient.Location}";
        unescapedApiVersionPrefix = apiVersion;
      }

      RetryConfig? gaosRetryConfig = null;
      var retryOptions = _apiClient.HttpOptions.RetryOptions;
      if (retryOptions != null)
      {
          int maxRetries = Math.Max(0, (retryOptions.Attempts ?? ApiClient.DefaultRetryAttempts) - 1);
          long maxIntervalMs = Math.Max(0L, (long)((retryOptions.MaxDelay ?? ApiClient.DefaultRetryMaxDelay) * 1000));
          var backoff = new BackoffStrategy(
              initialIntervalMs: Math.Max(0L, (long)((retryOptions.InitialDelay ?? ApiClient.DefaultRetryInitialDelay) * 1000)),
              maxIntervalMs: maxIntervalMs,
              maxElapsedTimeMs: maxRetries * maxIntervalMs,
              exponent: retryOptions.ExpBase ?? ApiClient.DefaultRetryExpBase
          );
          gaosRetryConfig = new RetryConfig(
              strategy: RetryConfig.RetryStrategy.ATTEMPT_COUNT_BACKOFF,
              backoff: backoff,
              retryConnectionErrors: true,
              maxRetries: maxRetries
          );
      }

      return new Google.GenAI.Interactions.GenAI(
          securitySource: () =>
          {
              var security = new Google.GenAI.Interactions.Models.Components.Security();
              if (_apiClient.ApiKey != null)
              {
                  security.ApiKey = _apiClient.ApiKey;
              }
              if (_apiClient.HttpOptions.Headers != null)
              {
                  security.DefaultHeaders = new Dictionary<string, string>();
                  foreach (var kvp in _apiClient.HttpOptions.Headers)
                  {
                      if (!kvp.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                      {
                          security.DefaultHeaders[kvp.Key] = kvp.Value;
                      }
                  }
              }
              return security;
          },
          serverUrl: _apiClient.HttpOptions.BaseUrl,
          apiVersion: apiVersion,
          userProject: (_apiClient.Credentials as GoogleCredential)?.QuotaProject,
          client: new GaosHttpClient(
              _apiClient.HttpClient,
              _apiClient.ApiKey != null ? null : _apiClient.Credentials,
              _apiClient.GetEffectiveTimeout(null),
              unescapedApiVersionPrefix),
          retryConfig: gaosRetryConfig
      );
    }

    static string? inferBaseUrl(bool vertexAI)
    {
      if (vertexAI)
        return vertexBaseUrl ?? Environment.GetEnvironmentVariable("GOOGLE_VERTEX_BASE_URL");
      else
        return geminiBaseUrl ?? Environment.GetEnvironmentVariable("GOOGLE_GEMINI_BASE_URL");
    }

    public static void setDefaultBaseUrl(string? vertexBaseUrl, string? geminiBaseUrl)
    {
      Client.vertexBaseUrl = vertexBaseUrl;
      Client.geminiBaseUrl = geminiBaseUrl;
    }

    /// <summary>
    /// Disposes the client and its underlying resources.
    /// </summary>
    public void Dispose()
    {
      Dispose(true);
      GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
      if (Interlocked.CompareExchange(ref _disposed, 1, 0) != 0)
      {
        return;
      }

      if (disposing)
      {
        _apiClient.Dispose();
      }
    }

    /// <summary>
    /// Asynchronously disposes the client and its underlying resources.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that represents the asynchronous dispose operation.</returns>
    public async ValueTask DisposeAsync()
    {
      if (Interlocked.CompareExchange(ref _disposed, 1, 0) != 0)
      {
        return;
      }
      await _apiClient.DisposeAsync();
      GC.SuppressFinalize(this);
    }
  }
}
