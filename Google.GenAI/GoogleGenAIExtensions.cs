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

using Google.Apis.Util;
using Google.GenAI;
using Google.GenAI.Types;

namespace Microsoft.Extensions.AI;

/// <summary>Provides implementations of Microsoft.Extensions.AI abstractions based on <see cref="Client"/>.</summary>
public static class GoogleGenAIExtensions
{
  /// <summary>
  /// Creates an <see cref="IChatClient"/> wrapper around the specified <see cref="Client"/>.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for chat requests if not specified in <see cref="ChatOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IChatClient"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
  /// <remarks>
  /// <para>
  /// In chat sessions created by this method, a response that stops before the model finishes is
  /// continued automatically: the same request is sent again with the response's continuation token
  /// until the model finishes, and the response is returned once, with the whole answer. Each of
  /// those requests is billed. Set <see cref="GenerateContentConfig.AutomaticContinuation"/> to
  /// <see langword="false"/> via <see cref="ChatOptions.RawRepresentationFactory"/> to turn this off.
  /// </para>
  /// </remarks>
  public static IChatClient AsIChatClient(this Client client, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIChatClient(client, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IChatClient"/> wrapper around the specified <see cref="Models"/>.
  /// </summary>
  /// <param name="models">The <see cref="Models"/> client to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for chat requests if not specified in <see cref="ChatOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IChatClient"/> that wraps the specified <see cref="Models"/> client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="models"/> is <see langword="null"/>.</exception>
  /// <remarks>
  /// <para>
  /// In chat sessions created by this method, a response that stops before the model finishes is
  /// continued automatically: the same request is sent again with the response's continuation token
  /// until the model finishes, and the response is returned once, with the whole answer. Each of
  /// those requests is billed. Set <see cref="GenerateContentConfig.AutomaticContinuation"/> to
  /// <see langword="false"/> via <see cref="ChatOptions.RawRepresentationFactory"/> to turn this off.
  /// </para>
  /// </remarks>
  public static IChatClient AsIChatClient(this Models models, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(models, nameof(models));
    return new GoogleGenAIChatClient(models, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IImageGenerator"/> wrapper around the specified <see cref="Client"/>.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for image generation requests if not specified in <see cref="ImageGenerationOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IImageGenerator"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
  public static IImageGenerator AsIImageGenerator(this Client client, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIImageGenerator(client, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IImageGenerator"/> wrapper around the specified <see cref="Models"/>.
  /// </summary>
  /// <param name="models">The <see cref="Models"/> client to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for image generation requests if not specified in <see cref="ImageGenerationOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IImageGenerator"/> that wraps the specified <see cref="Models"/> client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="models"/> is <see langword="null"/>.</exception>
  public static IImageGenerator AsIImageGenerator(this Models models, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(models, nameof(models));
    return new GoogleGenAIImageGenerator(models, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IEmbeddingGenerator"/> wrapper around the specified <see cref="Client"/>.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for image generation requests if not specified in <see cref="ImageGenerationOptions.ModelId"/>.</param>
  /// <param name="defaultModelDimensions">The number of dimensions to generate in each embedding.</param>
  /// <returns>An <see cref="IEmbeddingGenerator"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
  public static IEmbeddingGenerator<string, Embedding<float>> AsIEmbeddingGenerator(
    this Client client, string? defaultModelId = null, int? defaultModelDimensions = null)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIEmbeddingGenerator(client, defaultModelId, defaultModelDimensions);
  }

  /// <summary>
  /// Creates an <see cref="IEmbeddingGenerator"/> wrapper around the specified <see cref="Models"/>.
  /// </summary>
  /// <param name="models">The <see cref="Models"/> client to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for image generation requests if not specified in <see cref="ImageGenerationOptions.ModelId"/>.</param>
  /// <param name="defaultModelDimensions">The number of dimensions to generate in each embedding.</param>
  /// <returns>An <see cref="IEmbeddingGenerator"/> that wraps the specified <see cref="Models"/> client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="models"/> is <see langword="null"/>.</exception>
  public static IEmbeddingGenerator<string, Embedding<float>> AsIEmbeddingGenerator(
    this Models models, string? defaultModelId = null, int? defaultModelDimensions = null)
  {
    Utilities.ThrowIfNull(models, nameof(models));
    return new GoogleGenAIEmbeddingGenerator(models, defaultModelId, defaultModelDimensions);
  }

  /// <summary>
  /// Creates an <see cref="IHostedFileClient"/> wrapper around the specified <see cref="Client"/>.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <returns>An <see cref="IHostedFileClient"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
  /// <remarks>The hosted file client is only supported with the Gemini Developer API, not Vertex AI.</remarks>
  public static IHostedFileClient AsIHostedFileClient(this Client client)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIHostedFileClient(client);
  }

  /// <summary>
  /// Creates an <see cref="IHostedFileClient"/> wrapper around the specified <see cref="Files"/>.
  /// </summary>
  /// <param name="files">The <see cref="Files"/> client to wrap.</param>
  /// <returns>An <see cref="IHostedFileClient"/> that wraps the specified <see cref="Files"/> client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="files"/> is <see langword="null"/>.</exception>
  /// <remarks>The hosted file client is only supported with the Gemini Developer API, not Vertex AI.</remarks>
  public static IHostedFileClient AsIHostedFileClient(this Files files)
  {
    Utilities.ThrowIfNull(files, nameof(files));
    return new GoogleGenAIHostedFileClient(files);
  }

  /// <summary>
  /// Creates an <see cref="IRealtimeClient"/> wrapper around the specified <see cref="Client"/>
  /// for use with the Google GenAI Live API.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for realtime sessions.</param>
  /// <returns>An <see cref="IRealtimeClient"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
#if NET8_0_OR_GREATER
  [System.Diagnostics.CodeAnalysis.Experimental("MEAI001")]
#endif
  public static IRealtimeClient AsIRealtimeClient(this Client client, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIRealtimeClient(client, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IDecisionClient"/> wrapper around the Gemini Decisions API of the specified <see cref="Client"/>.
  /// </summary>
  /// <param name="client">The <see cref="Client"/> to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for decision requests if not specified in <see cref="DecisionOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IDecisionClient"/> that wraps the specified client.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
  /// <remarks>
  /// The Decisions API is part of the experimental Interactions API surface and is only documented for the Gemini Developer API.
  /// </remarks>
#if NET8_0_OR_GREATER
  [System.Diagnostics.CodeAnalysis.Experimental("MEAI001")]
#endif
  public static IDecisionClient AsIDecisionClient(this Client client, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(client, nameof(client));
    return new GoogleGenAIDecisionClient(client, defaultModelId);
  }

  /// <summary>
  /// Creates an <see cref="IDecisionClient"/> wrapper around the specified <see cref="Google.GenAI.Interactions.IDecisions"/> service.
  /// </summary>
  /// <param name="decisions">The <see cref="Google.GenAI.Interactions.IDecisions"/> service to wrap.</param>
  /// <param name="defaultModelId">The default model ID to use for decision requests if not specified in <see cref="DecisionOptions.ModelId"/>.</param>
  /// <returns>An <see cref="IDecisionClient"/> that wraps the specified <see cref="Google.GenAI.Interactions.IDecisions"/> service.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="decisions"/> is <see langword="null"/>.</exception>
#if NET8_0_OR_GREATER
  [System.Diagnostics.CodeAnalysis.Experimental("MEAI001")]
#endif
  public static IDecisionClient AsIDecisionClient(this Google.GenAI.Interactions.IDecisions decisions, string? defaultModelId = null)
  {
    Utilities.ThrowIfNull(decisions, nameof(decisions));
    return new GoogleGenAIDecisionClient(decisions, defaultModelId);
  }
}
