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
  /// Request-level prefix caching mode.  Omitting `cache_control` applies the project or platform
  /// default. This enum is not supported in Gemini platform.
  /// </summary>

  [JsonConverter(typeof(RequestCacheControlModeConverter))]
  public readonly record struct RequestCacheControlMode : IEquatable<RequestCacheControlMode> {
    public string Value { get; }

    private RequestCacheControlMode(string value) {
      Value = value;
    }

    /// <summary>
    /// Unspecified caching mode. Set `mode` explicitly when `cache_control` is provided on the
    /// request.
    /// </summary>
    public static RequestCacheControlMode ModeUnspecified { get; } = new("MODE_UNSPECIFIED");

    /// <summary>
    /// Disables all cache writes for this request while still allowing cached-read lookups.
    /// </summary>
    public static RequestCacheControlMode Off { get; } = new("OFF");

    public static IReadOnlyList<RequestCacheControlMode> AllValues {
      get;
    } = new[] { ModeUnspecified, Off };

    public static RequestCacheControlMode FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new RequestCacheControlMode("MODE_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new RequestCacheControlMode(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator RequestCacheControlMode(string value) => FromString(value);

    public bool Equals(RequestCacheControlMode other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class RequestCacheControlModeConverter : JsonConverter<RequestCacheControlMode> {
    public override RequestCacheControlMode Read(ref Utf8JsonReader reader,
                                                 System.Type typeToConvert,
                                                 JsonSerializerOptions options) {
      var value = reader.GetString();
      return RequestCacheControlMode.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, RequestCacheControlMode value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
