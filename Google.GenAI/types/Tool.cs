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

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.GenAI.Serialization;

namespace Google.GenAI.Types {
  /// <summary>
  /// Tool details of a tool that the model may use to generate a response.
  /// </summary>

  public record Tool {
    /// <summary>
    /// Optional. Retrieval tool type. System will always execute the provided retrieval tool(s) to
    /// get external knowledge to answer the prompt. Retrieval results are presented to the model
    /// for generation. This field is not supported in Gemini API.
    /// </summary>
    [JsonPropertyName("retrieval")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Retrieval ? Retrieval { get; set; }

    /// <summary>
    /// Optional. Tool to support the model interacting directly with the computer. If enabled, it
    /// automatically populates computer-use specific Function Declarations.
    /// </summary>
    [JsonPropertyName("computerUse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ComputerUse
        ? ComputerUse {
            get; set;
          }

    /// <summary>
    /// Optional. FileSearch tool type. Tool to retrieve knowledge from Semantic Retrieval corpora.
    /// This field is not supported in Gemini platform.
    /// </summary>
    [JsonPropertyName("fileSearch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FileSearch
        ? FileSearch {
            get; set;
          }

    /// <summary>
    /// Optional. GoogleSearch tool type. Tool to support Google Search in Model. Powered by Google.
    /// </summary>
    [JsonPropertyName("googleSearch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoogleSearch
        ? GoogleSearch {
            get; set;
          }

    /// <summary>
    /// Optional. Tool that allows grounding the model's response with geospatial context related to
    /// the user's query.
    /// </summary>
    [JsonPropertyName("googleMaps")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoogleMaps
        ? GoogleMaps {
            get; set;
          }

    /// <summary>
    /// Optional. CodeExecution tool type. Enables the model to execute code as part of generation.
    /// </summary>
    [JsonPropertyName("codeExecution")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ToolCodeExecution
        ? CodeExecution {
            get; set;
          }

    /// <summary>
    /// Optional. Tool to support searching public web data, powered by Vertex AI Search and Sec4
    /// compliance. This field is not supported in Gemini API.
    /// </summary>
    [JsonPropertyName("enterpriseWebSearch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnterpriseWebSearch
        ? EnterpriseWebSearch {
            get; set;
          }

    /// <summary>
    /// Optional. Function tool type. One or more function declarations to be passed to the model
    /// along with the current user query. Model may decide to call a subset of these functions by
    /// populating FunctionCall in the response. User should provide a FunctionResponse for each
    /// function call in the next turn. Based on the function responses, Model will generate the
    /// final response back to the user. Maximum 512 function declarations can be provided.
    /// </summary>
    [JsonPropertyName("functionDeclarations")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<FunctionDeclaration>
        ? FunctionDeclarations {
            get; set;
          }

    /// <summary>
    /// Optional. Specialized retrieval tool that is powered by Google Search.
    /// </summary>
    [JsonPropertyName("googleSearchRetrieval")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoogleSearchRetrieval
        ? GoogleSearchRetrieval {
            get; set;
          }

    /// <summary>
    /// Optional. If specified, Vertex AI will use Parallel.ai to search for information to answer
    /// user queries. The search results will be grounded on Parallel.ai and presented to the model
    /// for response generation. This field is not supported in Gemini API.
    /// </summary>
    [JsonPropertyName("parallelAiSearch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ToolParallelAiSearch
        ? ParallelAiSearch {
            get; set;
          }

    /// <summary>
    /// Optional. Tool to support URL context retrieval.
    /// </summary>
    [JsonPropertyName("urlContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UrlContext
        ? UrlContext {
            get; set;
          }

    /// <summary>
    /// Optional. MCP Servers to connect to. This field is not supported in Gemini platform.
    /// </summary>
    [JsonPropertyName("mcpServers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<McpServer>
        ? McpServers {
            get; set;
          }

    /// <summary>
    /// Optional. Uses Exa.ai to search for information to answer user queries. The search results
    /// will be grounded on Exa.ai and presented to the model for response generation. This field is
    /// not supported in Gemini API.
    /// </summary>
    [JsonPropertyName("exaAiSearch")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ToolExaAiSearch
        ? ExaAiSearch {
            get; set;
          }

    /// <summary>
    /// Deserializes a JSON string to a Tool object.
    /// </summary>
    /// <param name="jsonString">The JSON string to deserialize.</param>
    /// <param name="options">Optional JsonSerializerOptions.</param>
    /// <returns>The deserialized Tool object, or null if deserialization fails.</returns>
    public static Tool ? FromJson(string jsonString, JsonSerializerOptions? options = null) {
      try {
        return JsonSerializer.Deserialize(jsonString, JsonConfig.TypeInfo<Tool>(options));
      } catch (JsonException e) {
        Console.Error.WriteLine($"Error deserializing JSON: {e.ToString()}");
        return null;
      }
    }
  }
}
