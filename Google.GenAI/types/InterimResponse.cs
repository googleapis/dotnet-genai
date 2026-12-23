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
  /// Specifies whether the model gives an interim response before calling this function. This is a
  /// hint to the model, so the behavior is best effort. This field is currently only supported by
  /// the BidiGenerateContent method. This enum is not supported in Gemini API.
  /// </summary>

  [JsonConverter(typeof(InterimResponseConverter))]
  public readonly record struct InterimResponse : IEquatable<InterimResponse> {
    public string Value { get; }

    private InterimResponse(string value) {
      Value = value;
    }

    /// <summary>
    /// Defaults to `AUTO`.
    /// </summary>
    public static InterimResponse InterimResponseUnspecified {
      get;
    } = new("INTERIM_RESPONSE_UNSPECIFIED");

    /// <summary>
    /// Uses the model's default behavior.
    /// </summary>
    public static InterimResponse Auto { get; } = new("AUTO");

    /// <summary>
    /// The model gives an interim response before calling the function.
    /// </summary>
    public static InterimResponse Enabled { get; } = new("ENABLED");

    /// <summary>
    /// The model calls the function without an interim response.
    /// </summary>
    public static InterimResponse Disabled { get; } = new("DISABLED");

    public static IReadOnlyList<InterimResponse> AllValues {
      get;
    } = new[] { InterimResponseUnspecified, Auto, Enabled, Disabled };

    public static InterimResponse FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new InterimResponse("INTERIM_RESPONSE_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new InterimResponse(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator InterimResponse(string value) => FromString(value);

    public bool Equals(InterimResponse other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class InterimResponseConverter : JsonConverter<InterimResponse> {
    public override InterimResponse Read(ref Utf8JsonReader reader, System.Type typeToConvert,
                                         JsonSerializerOptions options) {
      var value = reader.GetString();
      return InterimResponse.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, InterimResponse value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
