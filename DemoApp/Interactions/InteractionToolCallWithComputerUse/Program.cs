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

using System.Text.Json;
using Google.GenAI;
using Google.GenAI.Interactions.Models.Interactions;

bool isVertex = args.Contains("--vertex", StringComparer.OrdinalIgnoreCase);
Console.WriteLine(isVertex ? "Running in Vertex AI mode." : "Running in Gemini API mode.");

Client client = isVertex ? new Client(vertexAI: true) : new Client();

ComputerUse computerUse = new()
{
    Environment = EnvironmentEnum.Browser
};

CreateModelInteraction params1 = new()
{
    Input = InteractionsInput.CreateStr("Open the browser and show me Google.com"),
    Model = Constants.InteractionModel,
    Tools = new List<Tool> { Tool.CreateComputerUse(computerUse) }
};

var response_interaction = await client.Interactions.CreateAsync(params1);
var interaction = response_interaction.Interaction;

Console.WriteLine($"Interaction ID: {interaction?.Id}");
Console.WriteLine($"Status: {interaction?.Status}");

foreach (var step in interaction?.Steps ?? [])
{
    if (step.Type.Equals(StepType.ModelOutput) && step.ModelOutputStep?.Content != null)
    {
        foreach (var output in step.ModelOutputStep.Content)
        {
            if (output.TextContent is { } text)
            {
                Console.WriteLine($"Output Text: {text.Text}");
            }
        }
    }
    if (step.Type.Equals(StepType.FunctionCall) && step.FunctionCallStep != null)
    {
        var fc = step.FunctionCallStep;
        Console.WriteLine($"Function Call: {fc.Name}");
        Console.WriteLine($"Arguments: {JsonSerializer.Serialize(fc.Arguments)}");
    }
}
