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

using System.Globalization;
using System.Text;
using System.Text.Json;

using Google.Apis.Util;
using Google.GenAI;
using Google.GenAI.Interactions;

using Native = Google.GenAI.Interactions.Models.Decisions;
using NativeContent = Google.GenAI.Interactions.Models.Interactions;
using NativeRequests = Google.GenAI.Interactions.Models.Requests;

namespace Microsoft.Extensions.AI;

/// <summary>Provides an <see cref="IDecisionClient"/> implementation based on the Gemini Decisions API.</summary>
#if NET8_0_OR_GREATER
[System.Diagnostics.CodeAnalysis.Experimental("MEAI001")]
#endif
internal sealed class GoogleGenAIDecisionClient : IDecisionClient
{
  /// <summary>The key into <see cref="DecisionAnswer.AdditionalProperties"/> used to report native confidence.</summary>
  private const string ConfidenceKey = "confidence";

  /// <summary>The key into <see cref="DecisionAnswer.AdditionalProperties"/> used to report why the prompt was blocked.</summary>
  private const string BlockReasonKey = "block_reason";

  /// <summary>The key into <see cref="DecisionAnswer.AdditionalProperties"/> used to report the service's block explanation.</summary>
  private const string BlockReasonMessageKey = "block_reason_message";

  private static readonly DecisionKind[] s_supportedKinds = { DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score };

  /// <summary>The wrapped <see cref="Client"/> instance (optional).</summary>
  private readonly Client? _client;

  /// <summary>The default model that should be used when no override is specified.</summary>
  private readonly string? _defaultModelId;

  /// <summary>The wrapped <see cref="IDecisions"/> instance, resolved lazily when created from a <see cref="Client"/>.</summary>
  private IDecisions? _decisions;

  /// <summary>Lazily-initialized metadata describing the implementation.</summary>
  private DecisionClientMetadata? _metadata;

  /// <summary>Initializes a new <see cref="GoogleGenAIDecisionClient"/> instance.</summary>
  public GoogleGenAIDecisionClient(Client client, string? defaultModelId)
  {
    _client = client;
    _defaultModelId = defaultModelId;
  }

  /// <summary>Initializes a new <see cref="GoogleGenAIDecisionClient"/> instance.</summary>
  public GoogleGenAIDecisionClient(IDecisions decisions, string? defaultModelId)
  {
    _decisions = decisions;
    _defaultModelId = defaultModelId;
  }

  // The Decisions service lives on the experimental Interactions client. Resolving it on first use avoids
  // creating that client (and emitting its preview warning) for callers who never send a decision.
  private IDecisions Decisions => _decisions ??= _client!.GetInteractionsClient().Decisions;

  /// <inheritdoc />
  public async Task<DecisionResponse> GetDecisionAsync(
      DecisionRequest request, DecisionOptions? options = null, CancellationToken cancellationToken = default)
  {
    Utilities.ThrowIfNull(request, nameof(request));

    if (request.State is null && request.Contents.Count == 0)
    {
      throw new ArgumentException("The decision request must provide state, contents, or both.", nameof(request));
    }

    (Native.CreateDecisionRequest body, NativeRequests.CreateDecisionOptions? nativeOptions) = CreateRequest(request, options);

    var envelope = await Decisions.CreateAsync(body, nativeOptions, cancellationToken).ConfigureAwait(false);
    Native.CreateDecisionResponse native = envelope.CreateDecisionResponseValue ??
        throw new InvalidOperationException("The Gemini decision response did not contain a body.");

    return FromNativeResponse(request, native, body.Model);
  }

  /// <inheritdoc />
  public object? GetService(System.Type serviceType, object? serviceKey = null)
  {
    Utilities.ThrowIfNull(serviceType, nameof(serviceType));

    if (serviceKey is null)
    {
      // Metadata creation is idempotent, so a race only produces an equivalent instance.
      if (serviceType == typeof(DecisionClientMetadata))
      {
        return _metadata ??= new DecisionClientMetadata(
            "gcp.gen_ai", new Uri("https://generativelanguage.googleapis.com/"), _defaultModelId, s_supportedKinds);
      }

      // Allow a consumer to "break glass" and access the underlying clients if they need them.
      if (serviceType == typeof(IDecisions))
      {
        return Decisions;
      }

      if (_client is not null && serviceType.IsInstanceOfType(_client))
      {
        return _client;
      }

      if (serviceType.IsInstanceOfType(this))
      {
        return this;
      }
    }

    return null;
  }

  /// <inheritdoc />
  void IDisposable.Dispose() { /* nop */ }

  /// <summary>Creates the native request body and options from <paramref name="request"/> and <paramref name="options"/>.</summary>
  private (Native.CreateDecisionRequest Body, NativeRequests.CreateDecisionOptions? Options) CreateRequest(
      DecisionRequest request, DecisionOptions? options)
  {
    // A RawRepresentationFactory lets the caller seed GenAI-specific request settings: a Decisions.CreateDecisionRequest
    // body (e.g., pre-populated Input, Model, or UnknownFields), a Requests.CreateDecisionOptions (e.g., ApiVersion,
    // Timeout, or RetryConfig), or a Requests.CreateDecisionRequest envelope carrying both. A seeded Model wins over
    // DecisionOptions.ModelId, matching how the other adapters in this library treat seeded requests.
    Native.CreateDecisionRequest result;
    NativeRequests.CreateDecisionOptions? nativeOptions = null;
    switch (options?.RawRepresentationFactory?.Invoke(this))
    {
      case Native.CreateDecisionRequest seededBody:
        result = seededBody;
        break;

      case NativeRequests.CreateDecisionOptions seededOptions:
        result = new Native.CreateDecisionRequest();
        nativeOptions = seededOptions;
        break;

      case NativeRequests.CreateDecisionRequest seededRequest:
        result = seededRequest.Body ?? new Native.CreateDecisionRequest();
        if (seededRequest.ApiVersion is not null)
        {
          nativeOptions = new NativeRequests.CreateDecisionOptions { ApiVersion = seededRequest.ApiVersion };
        }
        break;

      default:
        result = new Native.CreateDecisionRequest();
        break;
    }

    if (string.IsNullOrEmpty(result.Model))
    {
      result.Model = options?.ModelId ?? _defaultModelId ?? "";
    }

    result.Input = CreateInput(request, result.Input);

    result.Questions ??= new Dictionary<string, Native.Question>(StringComparer.Ordinal);
    foreach (DecisionQuestion question in request.Questions)
    {
      result.Questions[question.Id] = ToNativeQuestion(question);
    }

    return (result, nativeOptions);
  }

  /// <summary>Converts the shared state and contents into the native input, preserving any input seeded via <see cref="DecisionOptions.RawRepresentationFactory"/>.</summary>
  private static Native.Input CreateInput(DecisionRequest request, Native.Input? seededInput)
  {
    var items = new List<Native.DecisionInputContent>();

    if (seededInput is not null)
    {
      if (seededInput.Str is string seededText)
      {
        items.Add(Native.DecisionInputContent.CreateText(new NativeContent.TextContent { Text = seededText }));
      }
      else if (seededInput.DecisionInputContent is { } seededContent)
      {
        items.Add(seededContent);
      }
      else if (seededInput.ArrayOfDecisionInputContent is { } seededArray)
      {
        items.AddRange(seededArray);
      }
    }

    if (request.State is JsonElement state)
    {
      // The service has no JSON input type, so state is sent as text: a JSON string as its value and
      // anything else (including an explicit JSON null) as its raw JSON, so no part of it is dropped.
      string text = state.ValueKind == JsonValueKind.String ? state.GetString()! : state.GetRawText();
      items.Add(Native.DecisionInputContent.CreateText(new NativeContent.TextContent { Text = text }));
    }

    foreach (AIContent content in request.Contents)
    {
      items.Add(ToNativeInput(content));
    }

    // A single plain text input is sent in its string form, which is the simplest shape the API accepts.
    if (items.Count == 1 && items[0].TextContent is { Annotations: null, UnknownFields: null } single)
    {
      return Native.Input.CreateStr(single.Text);
    }

    return Native.Input.CreateArrayOfDecisionInputContent(items);
  }

  /// <summary>Converts an <see cref="AIContent"/> request input to a native input part.</summary>
  private static Native.DecisionInputContent ToNativeInput(AIContent content)
  {
    switch (content)
    {
      case { RawRepresentation: Native.DecisionInputContent raw }:
        return raw;

      case TextContent text:
        return Native.DecisionInputContent.CreateText(new NativeContent.TextContent { Text = text.Text });

      case DataContent data:
        return ToNativeMedia(data.MediaType, data.Base64Data.ToString(), uri: null) ?? throw UnsupportedInput(content);

      case UriContent uri:
        return ToNativeMedia(uri.MediaType, data: null, uri.Uri.ToString()) ?? throw UnsupportedInput(content);

      default:
        throw UnsupportedInput(content);
    }
  }

  /// <summary>Converts inline or referenced media to a native input part, or returns <see langword="null"/> when the media type is not supported.</summary>
  private static Native.DecisionInputContent? ToNativeMedia(string mediaType, string? data, string? uri)
  {
    if (HasTopLevelMediaType(mediaType, "image"))
    {
      return Native.DecisionInputContent.CreateImage(new NativeContent.ImageContent
      {
        Data = data, Uri = uri, MimeType = NativeContent.ImageContentMimeType.Of(mediaType),
      });
    }

    if (HasTopLevelMediaType(mediaType, "audio"))
    {
      return Native.DecisionInputContent.CreateAudio(new NativeContent.AudioContent
      {
        Data = data, Uri = uri, MimeType = NativeContent.AudioContentMimeType.Of(mediaType),
      });
    }

    if (HasTopLevelMediaType(mediaType, "video"))
    {
      return Native.DecisionInputContent.CreateVideo(new NativeContent.VideoContent
      {
        Data = data, Uri = uri, MimeType = NativeContent.VideoContentMimeType.Of(mediaType),
      });
    }

    // The Decisions API documents PDF as its only document input.
    if (string.Equals(mediaType, "application/pdf", StringComparison.OrdinalIgnoreCase))
    {
      return Native.DecisionInputContent.CreateDocument(new NativeContent.DocumentContent
      {
        Data = data, Uri = uri, MimeType = NativeContent.DocumentContentMimeType.Of(mediaType),
      });
    }

    return null;
  }

  private static bool HasTopLevelMediaType(string mediaType, string topLevelType) =>
      mediaType.Length > topLevelType.Length &&
      mediaType[topLevelType.Length] == '/' &&
      mediaType.StartsWith(topLevelType, StringComparison.OrdinalIgnoreCase);

  private static NotSupportedException UnsupportedInput(AIContent content) =>
      new NotSupportedException($"Content of type '{content.GetType().Name}' is not supported as a decision input by this client.");

  /// <summary>Converts a <see cref="DecisionQuestion"/> to a native question.</summary>
  private static Native.Question ToNativeQuestion(DecisionQuestion question)
  {
    switch (question)
    {
      case BinaryDecisionQuestion binary:
        string? trueDescription = ToDescriptionText(binary.TrueDescription);
        string? falseDescription = ToDescriptionText(binary.FalseDescription);
        return Native.Question.CreateNoul(new Native.NoulQuestion
        {
          Instructions = ToInstructions(
              binary.Instructions, Native.NoulQuestionInstructions.CreateStr, Native.NoulQuestionInstructions.CreateArrayOfDecisionInstructionContent),
          Criteria = trueDescription is null && falseDescription is null
              ? null
              : new Native.NoulCriteria { TrueDescription = trueDescription, FalseDescription = falseDescription },
        });

      case ChoiceDecisionQuestion choice:
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DecisionCandidate candidate in choice.Candidates)
        {
          options[candidate.Id] = ToDescriptionText(candidate.Description) ?? "";
        }

        return Native.Question.CreateChoice(new Native.ChoiceQuestion
        {
          Instructions = ToInstructions(
              choice.Instructions, Native.ChoiceQuestionInstructions.CreateStr, Native.ChoiceQuestionInstructions.CreateArrayOfDecisionInstructionContent),
          Criteria = options,
        });

      case ScoreDecisionQuestion score:
        // Levels are positional in the API; answers are mapped back to level IDs by position, not by this text.
        var levels = new List<string>(score.Levels.Count);
        foreach (DecisionScoreLevel level in score.Levels)
        {
          levels.Add(ToDescriptionText(level.Description) ?? "");
        }

        return Native.Question.CreateScore(new Native.ScoreQuestion
        {
          Instructions = ToInstructions(
              score.Instructions, Native.ScoreQuestionInstructions.CreateStr, Native.ScoreQuestionInstructions.CreateArrayOfDecisionInstructionContent),
          Criteria = levels,
        });

      default:
        throw new NotSupportedException($"Decision questions of type '{question.GetType().Name}' are not supported by this client.");
    }
  }

  /// <summary>Converts question instructions to the native instruction union, which accepts only text.</summary>
  private static T ToInstructions<T>(
      IList<AIContent> instructions,
      Func<string, T> createString,
      Func<List<Native.DecisionInstructionContent>, T> createArray)
  {
    // Instructions are required by the API, but MEAI allows them to be omitted (for example, a binary question
    // defined only by its outcome descriptions). An empty string keeps the question valid without inventing guidance.
    if (instructions.Count == 0)
    {
      return createString("");
    }

    if (instructions.Count == 1 && instructions[0] is TextContent single && single.RawRepresentation is not Native.DecisionInstructionContent)
    {
      return createString(single.Text);
    }

    var parts = new List<Native.DecisionInstructionContent>(instructions.Count);
    foreach (AIContent content in instructions)
    {
      parts.Add(content switch
      {
        { RawRepresentation: Native.DecisionInstructionContent raw } => raw,
        TextContent text => Native.DecisionInstructionContent.CreateText(new NativeContent.TextContent { Text = text.Text }),
        _ => throw new NotSupportedException(
            $"Content of type '{content.GetType().Name}' is not supported in decision instructions by this client."),
      });
    }

    return createArray(parts);
  }

  /// <summary>Converts a description to text, since the API supports only text descriptions.</summary>
  private static string? ToDescriptionText(IList<AIContent>? description)
  {
    if (description is null || description.Count == 0)
    {
      return null;
    }

    if (description.Count == 1 && description[0] is TextContent single)
    {
      return single.Text;
    }

    var builder = new StringBuilder();
    foreach (AIContent content in description)
    {
      if (content is not TextContent text)
      {
        throw new NotSupportedException(
            $"Content of type '{content.GetType().Name}' is not supported in candidate, level, or outcome descriptions by this client.");
      }

      builder.Append(text.Text);
    }

    return builder.ToString();
  }

  /// <summary>Converts the native response to a <see cref="DecisionResponse"/>.</summary>
  /// <remarks>
  /// Answers are correlated to questions by ID. Questions without an answer become <see cref="UnansweredDecisionAnswer"/>;
  /// when the prompt was blocked they are marked as refused. Answers for questions that were not asked are ignored.
  /// </remarks>
  private static DecisionResponse FromNativeResponse(DecisionRequest request, Native.CreateDecisionResponse native, string modelId)
  {
    Native.BlockReason? blockReason = native.PromptFeedback?.BlockReason;
    var answers = new List<DecisionAnswer>(request.Questions.Count);

    foreach (DecisionQuestion question in request.Questions)
    {
      Native.Answer? nativeAnswer = null;
      if (native.Answers is null || !native.Answers.TryGetValue(question.Id, out nativeAnswer) || nativeAnswer is null)
      {
        var unanswered = new UnansweredDecisionAnswer(question.Id, question.Kind);
        if (blockReason is not null)
        {
          unanswered.Reason = DecisionUnansweredReason.Refusal;
          unanswered.AdditionalProperties = new AdditionalPropertiesDictionary { [BlockReasonKey] = blockReason.Value };
          if (native.PromptFeedback!.BlockReasonMessage is { } message)
          {
            unanswered.AdditionalProperties[BlockReasonMessageKey] = message;
          }
        }

        answers.Add(unanswered);
        continue;
      }

      DecisionAnswer answer;
      try
      {
        answer = question switch
        {
          BinaryDecisionQuestion when nativeAnswer.NoulAnswer is { } noul =>
              new BinaryDecisionAnswer(question.Id, noul.Noul) { AdditionalProperties = Confidence(noul.Confidence) },
          ChoiceDecisionQuestion when nativeAnswer.ChoiceAnswer is { } choice => FromChoiceAnswer(question.Id, choice),
          ScoreDecisionQuestion score when nativeAnswer.ScoreAnswer is { } scoreAnswer => FromScoreAnswer(score, scoreAnswer),
          _ => throw new InvalidOperationException(
              $"The Gemini decision answer for question '{question.Id}' does not match the question kind."),
        };
      }
      catch (ArgumentException ex)
      {
        // The MEAI answer types validate probabilities and scores; surface service data problems as invalid responses.
        throw new InvalidOperationException($"The Gemini decision answer for question '{question.Id}' is invalid: {ex.Message}", ex);
      }

      answer.RawRepresentation = nativeAnswer;
      answers.Add(answer);
    }

    return new DecisionResponse(answers)
    {
      // The API does not echo the model, so report the one that was requested.
      ModelId = string.IsNullOrEmpty(modelId) ? null : modelId,
      Usage = native.Usage is { } usage ? ToUsageDetails(usage) : null,
      RawRepresentation = native,
    };
  }

  private static ChoiceDecisionAnswer FromChoiceAnswer(string questionId, Native.ChoiceAnswer answer)
  {
    var probabilities = new List<DecisionProbability>();
    if (answer.Probabilities is not null)
    {
      foreach (KeyValuePair<string, double> probability in answer.Probabilities)
      {
        probabilities.Add(new DecisionProbability(probability.Key, probability.Value));
      }
    }

    return new ChoiceDecisionAnswer(questionId, answer.Choice, probabilities)
    {
      AdditionalProperties = Confidence(answer.Confidence),
    };
  }

  private static ScoreDecisionAnswer FromScoreAnswer(ScoreDecisionQuestion question, Native.ScoreAnswer answer)
  {
    // The API keys score probabilities by zero-based level position ("0", "1", ...). Map them back to the
    // caller's level IDs, reported in level order, so they line up with ScoreDecisionQuestion.Levels.
    var byLevel = new double?[question.Levels.Count];
    if (answer.Probabilities is not null)
    {
      foreach (KeyValuePair<string, double> probability in answer.Probabilities)
      {
        if (!int.TryParse(probability.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
            index >= question.Levels.Count ||
            !string.Equals(index.ToString(CultureInfo.InvariantCulture), probability.Key, StringComparison.Ordinal))
        {
          throw new InvalidOperationException(
              $"The Gemini decision answer for question '{question.Id}' reports a probability for unknown level '{probability.Key}'.");
        }

        byLevel[index] = probability.Value;
      }
    }

    var probabilities = new List<DecisionProbability>();
    for (int i = 0; i < byLevel.Length; i++)
    {
      if (byLevel[i] is double value)
      {
        probabilities.Add(new DecisionProbability(question.Levels[i].Id, value));
      }
    }

    if (double.IsNaN(answer.Score) || double.IsInfinity(answer.Score))
    {
      throw new InvalidOperationException($"The Gemini decision answer for question '{question.Id}' contains a non-finite score.");
    }

    // The score is a probability-weighted level position; clamp it to absorb rounding at the ends of the scale.
    double score = Math.Min(Math.Max(answer.Score, 0d), question.Levels.Count - 1);

    return new ScoreDecisionAnswer(question.Id, score, probabilities)
    {
      AdditionalProperties = Confidence(answer.Confidence),
    };
  }

  private static AdditionalPropertiesDictionary Confidence(double confidence) =>
      new AdditionalPropertiesDictionary { [ConfidenceKey] = confidence };

  private static UsageDetails ToUsageDetails(NativeContent.Usage usage) => new UsageDetails
  {
    InputTokenCount = usage.TotalInputTokens,
    OutputTokenCount = usage.TotalOutputTokens,
    TotalTokenCount = usage.TotalTokens,
    CachedInputTokenCount = usage.TotalCachedTokens,
    ReasoningTokenCount = usage.TotalThoughtTokens,
  };
}
