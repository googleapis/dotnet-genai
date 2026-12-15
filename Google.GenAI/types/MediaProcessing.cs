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
  /// The strategy used by the model to process this part's media. This field is only meaningful for
  /// video parts (`inline_data` or `file_data` with a video MIME type). Non-video parts ignore this
  /// field.
  /// </summary>

  [JsonConverter(typeof(MediaProcessingConverter))]
  public readonly record struct MediaProcessing : IEquatable<MediaProcessing> {
    public string Value { get; }

    private MediaProcessing(string value) {
      Value = value;
    }

    /// <summary>
    /// Default value. The model uses its specific default processing strategy.
    /// </summary>
    public static MediaProcessing MediaProcessingUnspecified {
      get;
    } = new("MEDIA_PROCESSING_UNSPECIFIED");

    /// <summary>
    /// Fixed-rate frame extraction. The model extracts frames at a fixed rate and places all of
    /// them into the context.
    /// </summary>
    public static MediaProcessing Static { get; } = new("STATIC");

    /// <summary>
    /// Model-driven dynamic navigation. The model dynamically navigates the media. This is
    /// recommended for most use cases.
    /// </summary>
    public static MediaProcessing Agentic { get; } = new("AGENTIC");

    /// <summary>
    /// The server picks STATIC or AGENTIC for each video based on its duration. Short videos are
    /// processed statically and long videos agentically.
    /// </summary>
    public static MediaProcessing Auto { get; } = new("AUTO");

    public static IReadOnlyList<MediaProcessing> AllValues {
      get;
    } = new[] { MediaProcessingUnspecified, Static, Agentic, Auto };

    public static MediaProcessing FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new MediaProcessing("MEDIA_PROCESSING_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new MediaProcessing(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator MediaProcessing(string value) => FromString(value);

    public bool Equals(MediaProcessing other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class MediaProcessingConverter : JsonConverter<MediaProcessing> {
    public override MediaProcessing Read(ref Utf8JsonReader reader, System.Type typeToConvert,
                                         JsonSerializerOptions options) {
      var value = reader.GetString();
      return MediaProcessing.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, MediaProcessing value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
