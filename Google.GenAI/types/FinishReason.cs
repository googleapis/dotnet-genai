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

// Auto-generated code. Do not edit.

using System.Text.Json.Serialization;
using System.Collections.Generic;
using System.Text.Json;

namespace Google.GenAI.Types {
  /// <summary>
  /// Output only. The reason why the model stopped generating tokens. If empty, the model has not
  /// stopped generating.
  /// </summary>

  [JsonConverter(typeof(FinishReasonConverter))]
  public readonly record struct FinishReason : IEquatable<FinishReason> {
    public string Value { get; }

    private FinishReason(string value) {
      Value = value;
    }

    /// <summary>
    /// The finish reason is unspecified.
    /// </summary>
    public static FinishReason FinishReasonUnspecified { get; } = new("FINISH_REASON_UNSPECIFIED");

    /// <summary>
    /// The model reached a natural stopping point or a configured stop sequence.
    /// </summary>
    public static FinishReason Stop { get; } = new("STOP");

    /// <summary>
    /// The model generated the maximum number of tokens allowed by the `max_output_tokens`
    /// parameter.
    /// </summary>
    public static FinishReason MaxTokens { get; } = new("MAX_TOKENS");

    /// <summary>
    /// The model stopped generating because the content potentially violates safety policies. NOTE:
    /// When streaming, the `content` field is empty if content filters block the output.
    /// </summary>
    public static FinishReason Safety { get; } = new("SAFETY");

    /// <summary>
    /// The model stopped generating because the content may be a recitation from a source.
    /// </summary>
    public static FinishReason Recitation { get; } = new("RECITATION");

    /// <summary>
    /// The response candidate content was flagged for using an unsupported language. This enum
    /// value is not supported in Gemini platform.
    /// </summary>
    public static FinishReason Language { get; } = new("LANGUAGE");

    /// <summary>
    /// The model stopped generating for a reason not otherwise specified.
    /// </summary>
    public static FinishReason Other { get; } = new("OTHER");

    /// <summary>
    /// The model stopped generating because the content contains a term from a configured
    /// blocklist.
    /// </summary>
    public static FinishReason Blocklist { get; } = new("BLOCKLIST");

    /// <summary>
    /// The model stopped generating because the content may be prohibited.
    /// </summary>
    public static FinishReason ProhibitedContent { get; } = new("PROHIBITED_CONTENT");

    /// <summary>
    /// The model stopped generating because the content may contain sensitive personally
    /// identifiable information (SPII).
    /// </summary>
    public static FinishReason Spii { get; } = new("SPII");

    /// <summary>
    /// The model generated a function call that is syntactically invalid and can't be parsed.
    /// </summary>
    public static FinishReason MalformedFunctionCall { get; } = new("MALFORMED_FUNCTION_CALL");

    /// <summary>
    /// The generated image potentially violates safety policies.
    /// </summary>
    public static FinishReason ImageSafety { get; } = new("IMAGE_SAFETY");

    /// <summary>
    /// The generated image may contain prohibited content.
    /// </summary>
    public static FinishReason ImageProhibitedContent { get; } = new("IMAGE_PROHIBITED_CONTENT");

    /// <summary>
    /// The image generation stopped for a reason not otherwise specified.
    /// </summary>
    public static FinishReason ImageOther { get; } = new("IMAGE_OTHER");

    /// <summary>
    /// The model was expected to generate an image, but didn't.
    /// </summary>
    public static FinishReason NoImage { get; } = new("NO_IMAGE");

    /// <summary>
    /// The generated image may be a recitation from a source.
    /// </summary>
    public static FinishReason ImageRecitation { get; } = new("IMAGE_RECITATION");

    /// <summary>
    /// The model generated a function call that is semantically invalid. This can happen, for
    /// example, if function calling is not enabled or the generated function is not in the function
    /// declaration.
    /// </summary>
    public static FinishReason UnexpectedToolCall { get; } = new("UNEXPECTED_TOOL_CALL");

    /// <summary>
    /// The model made too many tool calls in a single request, so the server-side tool loop stopped
    /// before the model returned a final answer.
    /// </summary>
    public static FinishReason TooManyToolCalls { get; } = new("TOO_MANY_TOOL_CALLS");

    /// <summary>
    /// Request has at least one thought signature missing. This enum value is not supported in
    /// Gemini platform.
    /// </summary>
    public static FinishReason MissingThoughtSignature { get; } = new("MISSING_THOUGHT_SIGNATURE");

    /// <summary>
    /// Finishes due to malformed response.
    /// </summary>
    public static FinishReason MalformedResponse { get; } = new("MALFORMED_RESPONSE");

    /// <summary>
    /// Request was filtered by an escalation rule. This enum value is not supported in Gemini
    /// platform.
    /// </summary>
    public static FinishReason Escalation { get; } = new("ESCALATION");

    /// <summary>
    /// Indicates that token generation stopped because the user account is limited or disabled due
    /// to Prohibited Use Policy (PUP) violations. This enum value is not supported in Gemini
    /// platform.
    /// </summary>
    public static FinishReason PupLimitedDisabled { get; } = new("PUP_LIMITED_DISABLED");

    /// <summary>
    /// Token generation was stopped because the response reached the per-request token limit, but
    /// generation is not yet complete. The model response can be continued via a subsequent request
    /// using the returned `continuation_token`.
    /// </summary>
    public static FinishReason Continuation { get; } = new("CONTINUATION");

    /// <summary>
    /// The model response was blocked by Model Armor. This enum value is not supported in Gemini
    /// API.
    /// </summary>
    public static FinishReason ModelArmor { get; } = new("MODEL_ARMOR");

    public static IReadOnlyList<FinishReason> AllValues {
      get;
    } = new[] { FinishReasonUnspecified,
                Stop,
                MaxTokens,
                Safety,
                Recitation,
                Language,
                Other,
                Blocklist,
                ProhibitedContent,
                Spii,
                MalformedFunctionCall,
                ImageSafety,
                ImageProhibitedContent,
                ImageOther,
                NoImage,
                ImageRecitation,
                UnexpectedToolCall,
                TooManyToolCalls,
                MissingThoughtSignature,
                MalformedResponse,
                Escalation,
                PupLimitedDisabled,
                Continuation,
                ModelArmor };

    public static FinishReason FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new FinishReason("FINISH_REASON_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new FinishReason(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator FinishReason(string value) => FromString(value);

    public bool Equals(FinishReason other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class FinishReasonConverter : JsonConverter<FinishReason> {
    public override FinishReason Read(ref Utf8JsonReader reader, System.Type typeToConvert,
                                      JsonSerializerOptions options) {
      var value = reader.GetString();
      return FinishReason.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, FinishReason value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
