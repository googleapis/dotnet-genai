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
  /// How the model uses this image.
  /// </summary>

  [JsonConverter(typeof(ImageReferenceTypeConverter))]
  public readonly record struct ImageReferenceType : IEquatable<ImageReferenceType> {
    public string Value { get; }

    private ImageReferenceType(string value) {
      Value = value;
    }

    /// <summary>
    /// Default value. No masked-editing role is assigned to the image.
    /// </summary>
    public static ImageReferenceType ReferenceTypeUnspecified {
      get;
    } = new("REFERENCE_TYPE_UNSPECIFIED");

    /// <summary>
    /// The image to edit; the mask is applied to it. At most one per turn. If no image is marked,
    /// the model selects the image to edit.
    /// </summary>
    public static ImageReferenceType BaseImage { get; } = new("BASE_IMAGE");

    /// <summary>
    /// A mask over the base image. White pixels mark the area to edit. Exactly one per masked edit;
    /// must match the base image's size.
    /// </summary>
    public static ImageReferenceType Mask { get; } = new("MASK");

    public static IReadOnlyList<ImageReferenceType> AllValues {
      get;
    } = new[] { ReferenceTypeUnspecified, BaseImage, Mask };

    public static ImageReferenceType FromString(string value) {
      if (string.IsNullOrEmpty(value)) {
        return new ImageReferenceType("REFERENCE_TYPE_UNSPECIFIED");
      }

      foreach (var known in AllValues) {
        if (known.Value == value) {
          return known;
        }
      }

      return new ImageReferenceType(value);
    }

    public override string ToString() => Value ?? string.Empty;

    public static implicit operator ImageReferenceType(string value) => FromString(value);

    public bool Equals(ImageReferenceType other) => Value == other.Value;

    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
  }

  public class ImageReferenceTypeConverter : JsonConverter<ImageReferenceType> {
    public override ImageReferenceType Read(ref Utf8JsonReader reader, System.Type typeToConvert,
                                            JsonSerializerOptions options) {
      var value = reader.GetString();
      return ImageReferenceType.FromString(value);
    }

    public override void Write(Utf8JsonWriter writer, ImageReferenceType value,
                               JsonSerializerOptions options) {
      writer.WriteStringValue(value.Value);
    }
  }
}
