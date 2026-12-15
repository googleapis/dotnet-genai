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

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.GenAI.Serialization;

namespace Google.GenAI.Types {
  /// <summary>
  /// Response message for PredictionService.GenerateContent.
  /// </summary>

  public record GenerateContentResponse {
    /// <summary>
    /// Used to retain the full HTTP response.
    /// </summary>
    [JsonPropertyName("sdkHttpResponse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HttpResponse ? SdkHttpResponse { get; set; }

    /// <summary>
    /// Response variations returned by the model.
    /// </summary>
    [JsonPropertyName("candidates")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Candidate>
        ? Candidates {
            get; set;
          }

    /// <summary>
    /// Output only. Timestamp when the request is made to the server. This field is not supported
    /// in Gemini API.
    /// </summary>
    [JsonPropertyName("createTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime
        ? CreateTime {
            get; set;
          }

    /// <summary>
    /// Output only. The model version used to generate the response.
    /// </summary>
    [JsonPropertyName("modelVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? ModelVersion {
            get; set;
          }

    /// <summary>
    /// Output only. Content filter results for a prompt sent in the request. Note: Sent only in the
    /// first stream chunk. Only happens when no candidates were generated due to content
    /// violations.
    /// </summary>
    [JsonPropertyName("promptFeedback")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GenerateContentResponsePromptFeedback
        ? PromptFeedback {
            get; set;
          }

    /// <summary>
    /// Output only. response_id is used to identify each response. It is the encoding of the
    /// event_id.
    /// </summary>
    [JsonPropertyName("responseId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? ResponseId {
            get; set;
          }

    /// <summary>
    /// Usage metadata about the response(s).
    /// </summary>
    [JsonPropertyName("usageMetadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GenerateContentResponseUsageMetadata
        ? UsageMetadata {
            get; set;
          }

    /// <summary>
    /// Output only. The current model status of this model. This field is not supported in Gemini
    /// platform.
    /// </summary>
    [JsonPropertyName("modelStatus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModelStatus
        ? ModelStatus {
            get; set;
          }

    /// <summary>
    /// Deserializes a JSON string to a GenerateContentResponse object.
    /// </summary>
    /// <param name="jsonString">The JSON string to deserialize.</param>
    /// <param name="options">Optional JsonSerializerOptions.</param>
    /// <returns>The deserialized GenerateContentResponse object, or null if deserialization
    /// fails.</returns>
    public static GenerateContentResponse
        ? FromJson(string jsonString, JsonSerializerOptions? options = null) {
      try {
        return JsonSerializer.Deserialize(jsonString,
                                          JsonConfig.TypeInfo<GenerateContentResponse>(options));
      } catch (JsonException e) {
        Console.Error.WriteLine($"Error deserializing JSON: {e.ToString()}");
        return null;
      }
    }

    /// <summary>
    /// Returns the concatenation of all text parts from the first candidate.
    /// Non-text parts are ignored. Returns null if no text parts are present.
    /// </summary>
    public string ? Text {
      get {
        var parts = Candidates?.FirstOrDefault()?.Content?.Parts;
        if (parts == null)
          return null;
        var textParts = parts.Where(p => p.Text != null).Select(p => p.Text!).ToList();
        return textParts.Count == 0 ? null : string.Concat(textParts);
      }
    }

    /// <summary>
    /// Returns the list of function calls from the first candidate.
    /// Returns null if no function call parts are present.
    /// </summary>
    public List<FunctionCall> ? FunctionCalls {
      get {
        var calls = Candidates?.FirstOrDefault()?.Content?.Parts
            ?.Where(p => p.FunctionCall != null).Select(p => p.FunctionCall!).ToList();
        return (calls == null || calls.Count == 0) ? null : calls;
      }
    }

    /// <summary>
    /// Returns the executable code string from the first candidate's first executable code part.
    /// Returns null if no executable code parts are present.
    /// </summary>
    public string? ExecutableCode => Candidates?.FirstOrDefault()?.Content?.Parts
        ?.FirstOrDefault(p => p.ExecutableCode != null)?.ExecutableCode?.Code;

    /// <summary>
    /// Returns the code execution result output from the first candidate's first result part.
    /// Returns null if no code execution result parts are present.
    /// </summary>
    public string? CodeExecutionResult => Candidates?.FirstOrDefault()?.Content?.Parts
        ?.FirstOrDefault(p => p.CodeExecutionResult != null)?.CodeExecutionResult?.Output;

    /// <summary>
    /// Returns the parts from the first candidate's content.
    /// Returns null if there are no candidates or no content.
    /// </summary>
    public List<Part>? Parts => Candidates?.FirstOrDefault()?.Content?.Parts;

    /// <summary>
    /// Returns the prompt token count from the initial request prior to any continuation hops.
    /// </summary>
    [JsonIgnore]
    public int? InitialPromptTokenCount => UsageMetadata?.InitialPromptTokenCount;
  }
}
