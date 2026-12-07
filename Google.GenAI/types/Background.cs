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
  /// Background transparency mode for generated images.
  /// </summary>

  [JsonConverter(typeof(BackgroundConverter))]
  public readonly record struct Background : IEquatable<Background> {
    public string Value { get; }

    private Background(string value) {
      Value = value;
    }

    /// <summary>
    /// Default value. Treated as `AUTO`.
    /// </summary>
    public static Background BackgroundUnspecified { get; } = new("BACKGROUND_UNSPECIFIED");

    /// <summary>
    /// The model automatically decides whether the background is transparent or opaque based on the
    /// prompt. Supported when the output MIME type is `image/png`, `image/jpeg`, or unset (when
    /// unset, transparent images are returned as `image/png` and opaque images as `image/jpeg`).
    /// </summary>
    public static Background Auto { get; } = new("AUTO");

    /// <summary>
    /// Generates an image with a transparent background. Supported when the output MIME type is
    /// `image/png` or unset (unset returns `image/png`); fails with `INVALID_ARGUMENT` when the
    /// output MIME type is `image/jpeg`.
    /// </summary>
    public static Background Transparent { get; } = new("TRANSPARENT");

    /// <summary>
    /// Generates an image with an opaque background.
    /// </summary>
    public static Background Opaque { get; } = new("OPAQUE");

    public static IReadOnlyList<Background> AllValues {
      get;
    } = new[] { BackgroundUnspecified, Auto, Transparent, Opaque };

    public static Background FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new Background("BACKGROUND_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new Background(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator Background(string value) => FromString(value);

    public bool Equals(Background other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class BackgroundConverter : JsonConverter<Background> {
    public override Background Read(ref Utf8JsonReader reader, System.Type typeToConvert,
                                    JsonSerializerOptions options) {
      var value = reader.GetString();
      return Background.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, Background value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
