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

using Google.GenAI;
using Google.GenAI.Interactions.Models.Interactions;


bool isVertex = args.Contains("--vertex", StringComparer.OrdinalIgnoreCase);
Console.WriteLine(isVertex ? "Running in Vertex AI mode." : "Running in Gemini API mode.");

if (isVertex)
{
    Console.WriteLine("Interactions API is not yet supported on Vertex AI");
    return;
}

Client client = new Client(vertexAI: isVertex);

CreateModelInteraction params1 = new()
{
    Model = Constants.InteractionImageModel,
    ResponseModalities = new List<ResponseModality> { ResponseModality.Image },
    Input = InteractionsInput.CreateStr("Generate an image of a futuristic cityscape at sunset.")
};

var response_interaction = await client.Interactions.CreateAsync(params1);
var interaction = response_interaction.Interaction;

Console.WriteLine($"Interaction ID: {interaction?.Id}");
Console.WriteLine($"Status: {interaction?.Status}");

if (interaction?.OutputImage?.Data != null && interaction.OutputImage.Data.Length > 100)
{
    Console.WriteLine(
        $"Output: [Content with large data] Data={interaction.OutputImage.Data.Substring(0, 100)}... [truncated]");
}
else if (interaction?.OutputImage != null)
{
    Console.WriteLine($"Output: {interaction.OutputImage.Data}");
}
