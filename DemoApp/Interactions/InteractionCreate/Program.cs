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

using Google.GenAI;
using Google.GenAI.Interactions.Models.Interactions;

bool isVertex = args.Contains("--vertex", StringComparer.OrdinalIgnoreCase);
Console.WriteLine(isVertex ? "Running in Vertex AI mode." : "Running in Gemini API mode.");

Client client = isVertex ? new Client(vertexAI: true) : new Client();

CreateModelInteraction parameters = new()
{
    Input = InteractionsInput.CreateStr("What is your name?"),
    Model = Constants.InteractionModel,
};

var response_interaction = await client.Interactions.CreateAsync(parameters);
var interaction = response_interaction.Interaction;

Console.WriteLine($"Interaction ID: {interaction?.Id}");
Console.WriteLine($"Status: {interaction?.Status}");

Console.WriteLine($"Output: {interaction?.OutputText}");
