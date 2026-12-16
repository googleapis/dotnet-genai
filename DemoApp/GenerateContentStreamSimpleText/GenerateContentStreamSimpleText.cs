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
using Google.GenAI.Types;

public class GenerateContentStreamSimpleText {
  public static async Task SendRequestAsync() {
    string apiKey = System.Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    var geminiClient = new Client(apiKey: apiKey);

    try {
      Console.WriteLine("=== Gemini API Streaming Response ===");
      Console.Write("Response: ");

      await foreach (var chunk in geminiClient.Models.GenerateContentStreamAsync(
                         model: Constants.GeminiModelName,
                         contents: "Tell me a short story about a brave knight.")) {
        Console.Write(chunk.Text);
      }
      Console.WriteLine("\n=== End of Gemini Streaming ===\n");
    } catch (ClientError ex) {
      Console.WriteLine($"Client error occurred with Gemini API: {ex.Message}");
      Console.WriteLine($"Status Code: {ex.StatusCode}, Status: {ex.Status}");
    } catch (ServerError ex) {
      Console.WriteLine($"Server error occurred with Gemini API: {ex.Message}");
      Console.WriteLine($"Status Code: {ex.StatusCode}, Status: {ex.Status}");
    } catch (HttpRequestException ex) {
      Console.WriteLine($"HTTP error occurred with Gemini API: {ex.Message}");
    }

    string project = System.Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT");
    if (string.IsNullOrEmpty(project)) {
      Console.WriteLine("Skipping Vertex AI Streaming test (GOOGLE_CLOUD_PROJECT not set).");
      return;
    }
    string location = System.Environment.GetEnvironmentVariable("GOOGLE_CLOUD_LOCATION") ?? "us-central1";
    Content contents = new Content {
      Role = "user",
      Parts = new List<Part> { new Part { Text = "Tell me a short story about a brave knight." } }
    };

    try {
      var vertexClient = new Client(project: project, location: location, vertexAI: true);
      Console.WriteLine("=== Vertex AI Streaming Response ===");
      Console.Write("Response: ");

      await foreach (var chunk in vertexClient.Models.GenerateContentStreamAsync(
                         model: Constants.GeminiModelName, contents: contents)) {
        Console.Write(chunk.Text);
      }
      Console.WriteLine("\n=== End of Vertex AI Streaming ===\n");
    } catch (ClientError ex) {
      Console.WriteLine($"Client error occurred with Vertex AI: {ex.Message}");
      Console.WriteLine($"Status Code: {ex.StatusCode}, Status: {ex.Status}");
    } catch (ServerError ex) {
      Console.WriteLine($"Server error occurred with Vertex AI: {ex.Message}");
      Console.WriteLine($"Status Code: {ex.StatusCode}, Status: {ex.Status}");
    } catch (Exception ex) {
      Console.WriteLine($"An error occurred with Vertex AI: {ex.Message}");
    }
  }
}
