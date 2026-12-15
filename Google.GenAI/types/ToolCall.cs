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
  /// A predicted server-side `ToolCall` returned from the model. This message contains information
  /// about a tool that the model wants to invoke. The client is NOT expected to execute this
  /// `ToolCall`. Instead, the client should pass this `ToolCall` back to the API in a subsequent
  /// turn within a `Content` message, along with the corresponding `ToolResponse`.
  /// </summary>

  public record ToolCall {
    /// <summary>
    /// Optional. Unique identifier of the tool call. The server returns the tool response with the
    /// matching `id`.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ? Id { get; set; }

    /// <summary>
    /// Optional. The type of tool that was called.
    /// </summary>
    [JsonPropertyName("toolType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ToolType
        ? ToolType {
            get; set;
          }

    /// <summary>
    /// Optional. The tool call arguments. Example: {"arg1" : "value1", "arg2" : "value2" , ...}
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, object>
        ? Args {
            get; set;
          }

    /// <summary>
    /// Optional. The name of the tool that was called. This field is not supported in Gemini
    /// platform.
    /// </summary>
    [JsonPropertyName("toolName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? ToolName {
            get; set;
          }

    /// <summary>
    /// Deserializes a JSON string to a ToolCall object.
    /// </summary>
    /// <param name="jsonString">The JSON string to deserialize.</param>
    /// <param name="options">Optional JsonSerializerOptions.</param>
    /// <returns>The deserialized ToolCall object, or null if deserialization fails.</returns>
    public static ToolCall ? FromJson(string jsonString, JsonSerializerOptions? options = null) {
      try {
        return JsonSerializer.Deserialize(jsonString, JsonConfig.TypeInfo<ToolCall>(options));
      } catch (JsonException e) {
        Console.Error.WriteLine($"Error deserializing JSON: {e.ToString()}");
        return null;
      }
    }
  }
}
