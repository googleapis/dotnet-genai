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

global using Google.GenAI.DemoApp;
using Google.GenAI.Interactions.Models.Interactions;

namespace Google.GenAI.DemoApp;

/// <summary>
/// Centralized constants and model names for DemoApp examples.
/// </summary>
public static class Constants
{
    /// <summary>
    /// The default Gemini model to be used in the examples.
    /// </summary>
    public const string GeminiModelName = "gemini-3.5-flash";

    public const string Gemini25Flash = "gemini-2.5-flash";
    public const string Gemini25FlashLite = "gemini-2.5-flash-lite";
    public const string GeminiLiveModelName = "gemini-live-2.5-flash";
    public const string GeminiLiveModelNamePreview = "gemini-3.1-flash-live-preview";
    public const string GeminiAudioModelName = "gemini-2.5-flash-preview-tts";
    public const string GeminiImageGenerationModelName = "gemini-3.1-flash-image";
    public const string ImagenGenerateModelName = "imagen-4.0-generate-001";
    public const string ImagenCapabilityModelName = "imagen-3.0-capability-001";
    public const string ImagenIngredientsModelName = "imagen-4.0-ingredients-preview";
    public const string VirtualTryOnModelName = "virtual-try-on-001";
    public const string SegmentImageModelName = "image-segmentation-001";
    public const string VeoModelName = "veo-3.1-generate-preview";
    public const string EmbeddingModelName = "gemini-embedding-2";
    public const string DeepResearchAgentName = "deep-research-pro-preview-12-2025";
    public const string UploadFilePath = "./resources/test.txt";

    /// <summary>
    /// The default model instance for Interactions API requests.
    /// </summary>
    public static readonly Model InteractionModel = Model.Of(GeminiModelName);

    /// <summary>
    /// The audio model instance for Interactions API requests.
    /// </summary>
    public static readonly Model InteractionAudioModel = Model.Of(GeminiAudioModelName);

    /// <summary>
    /// The image model instance for Interactions API requests.
    /// </summary>
    public static readonly Model InteractionImageModel = Model.Of(GeminiImageGenerationModelName);
}
