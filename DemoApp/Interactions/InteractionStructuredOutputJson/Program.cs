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

var schema = new Dictionary<string, object>
{
    ["type"] = "array",
    ["items"] = new Dictionary<string, object>
    {
        ["type"] = "string"
    },
    ["description"] = "A list of colors"
};

CreateModelInteraction params1 = new()
{
    Model = Constants.InteractionModel,
    Input = InteractionsInput.CreateStr("Which are the colors of a rainbow"),
    ResponseFormat = CreateModelInteractionResponseFormat.CreateResponseFormat(
        ResponseFormat.CreateTextResponseFormat(new TextResponseFormat
        {
            MimeType = TextResponseFormatMimeType.ApplicationJson,
            Schema = schema
        })
    )
};

var response_interaction = await client.Interactions.CreateAsync(params1);
var interaction = response_interaction.Interaction;

Console.WriteLine($"Interaction ID: {interaction?.Id}, Status: {interaction?.Status}");
Console.WriteLine($"Output: {interaction?.OutputText}");
