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

// First, create an interaction to get an ID.
CreateModelInteraction createParams = new()
{
    Input = InteractionsInput.CreateStr("Why is the sky blue?"),
    Model = Constants.InteractionModel,
};

var response_createdInteraction = await client.Interactions.CreateAsync(createParams);
var createdInteraction = response_createdInteraction.Interaction;
string id = createdInteraction?.Id ?? throw new InvalidOperationException("No interaction ID returned.");
Console.WriteLine($"Created Interaction ID: {id}");

// Now, retrieve the interaction using the ID.
var response_retrievedInteraction = await client.Interactions.GetAsync(id);
var retrievedInteraction = response_retrievedInteraction.Interaction;
Console.WriteLine($"Retrieved Interaction ID: {retrievedInteraction?.Id}");
Console.WriteLine($"Status: {retrievedInteraction?.Status}");

// Print the text outputs from the retrieved interaction.
Console.WriteLine($"Output: {retrievedInteraction?.OutputText}");
