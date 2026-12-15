// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#nullable enable
namespace Google.GenAI.Interactions.Models.Interactions
{
    using System.Collections.Generic;

    /// <summary>
    /// Populates the SDK-only convenience fields on an <see cref="Interaction"/>
    /// (<c>OutputText</c>, <c>OutputImage</c>, <c>OutputAudio</c>, <c>OutputVideo</c>)
    /// from the interaction's steps.
    /// </summary>
    /// <remarks>
    /// Only the steps after the last <c>user_input</c> step (i.e. the model's response
    /// to the current request) are considered. Runs whenever <see cref="Interaction.Steps"/> is set.
    /// </remarks>
    internal static class InteractionOutputs
    {
        /// <summary>
        /// Computes and sets the output convenience fields on <paramref name="interaction"/>.
        /// Fields are only set when a value is found; otherwise they are left unchanged.
        /// </summary>
        /// <param name="interaction">The interaction to update.</param>
        /// <returns>The same interaction instance, for chaining.</returns>
        public static Interaction? Populate(Interaction? interaction)
        {
            if (interaction == null)
            {
                return interaction;
            }

            List<Step> steps = interaction.Steps ?? new List<Step>();

            string? outputText = ComputeOutputText(steps);
            if (!string.IsNullOrEmpty(outputText))
            {
                interaction.OutputText = outputText;
            }

            ImageContent? outputImage = null;
            AudioContent? outputAudio = null;
            VideoContent? outputVideo = null;
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                Step? step = steps[i];
                if (step == null)
                {
                    continue;
                }
                if (step.UserInputStep != null)
                {
                    break;
                }
                List<Content>? content = step.ModelOutputStep?.Content;
                if (content == null)
                {
                    continue;
                }
                for (int j = content.Count - 1; j >= 0; j--)
                {
                    Content? item = content[j];
                    if (item == null)
                    {
                        continue;
                    }
                    if (outputImage == null && item.ImageContent != null)
                    {
                        outputImage = item.ImageContent;
                    }
                    if (outputAudio == null && item.AudioContent != null)
                    {
                        outputAudio = item.AudioContent;
                    }
                    if (outputVideo == null && item.VideoContent != null)
                    {
                        outputVideo = item.VideoContent;
                    }
                }
            }

            if (outputImage != null)
            {
                interaction.OutputImage = outputImage;
            }
            if (outputAudio != null)
            {
                interaction.OutputAudio = outputAudio;
            }
            if (outputVideo != null)
            {
                interaction.OutputVideo = outputVideo;
            }
            return interaction;
        }

        /// <summary>
        /// Concatenates the trailing run of text content produced by the model in response
        /// to the current request. Thought steps and empty model outputs are skipped; a
        /// user input, a tool step after text was found, or non-text content after text
        /// was found ends the run.
        /// </summary>
        private static string ComputeOutputText(List<Step> steps)
        {
            var textParts = new List<string>();
            bool collecting = false;

            for (int i = steps.Count - 1; i >= 0; i--)
            {
                Step? step = steps[i];
                if (step == null)
                {
                    continue;
                }
                if (step.UserInputStep != null)
                {
                    break;
                }
                if (step.ThoughtStep != null)
                {
                    continue;
                }
                if (step.ModelOutputStep == null)
                {
                    if (collecting)
                    {
                        break;
                    }
                    continue;
                }
                List<Content>? content = step.ModelOutputStep.Content;
                if (content == null)
                {
                    continue;
                }

                for (int j = content.Count - 1; j >= 0; j--)
                {
                    Content? item = content[j];
                    if (item == null)
                    {
                        continue;
                    }
                    if (item.TextContent != null)
                    {
                        collecting = true;
                        textParts.Add(item.TextContent.Text ?? "");
                    }
                    else if (collecting)
                    {
                        return Join(textParts);
                    }
                }
            }

            return Join(textParts);
        }

        private static string Join(List<string> reversedParts)
        {
            reversedParts.Reverse();
            return string.Concat(reversedParts);
        }
    }
}
