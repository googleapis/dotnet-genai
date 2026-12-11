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

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Google.GenAI.Types;


namespace Google.GenAI
{
  /// <summary>
  /// Transformers for GenAI SDK.
  /// </summary>
  internal static class Transformers
  {
    /// <summary>
    /// Transforms a model name to the correct format for the API.
    /// </summary>
    /// <param name="apiClient">The API client to use for transformation.</param>
    /// <param name="origin">The model name to transform, can only be a string.</param>
    /// <returns>The transformed model name.</returns>
    /// <exception cref="ArgumentException">If the object is not a supported type.</exception>
    internal static string? TModel(ApiClient apiClient, object origin)
    {
      string? model;
      if (origin == null)
      {
        return null;
      }
      else if (origin is string strModel)
      {
        model = strModel;
      }
      else if (origin is JsonNode jsonNode)
      {
        model = jsonNode.ToString();
        model = model.Replace("\"", "");
      }
      else
      {
        throw new ArgumentException($"Unsupported model type: {origin.GetType()}");
      }

      if (model.Length == 0)
      {
        throw new ArgumentException("model is required.");
      }
      if (model.Contains("..") || model.Contains("?") || model.Contains("&"))
      {
        throw new ArgumentException("invalid model parameter.");
      }
      if (apiClient.VertexAI)
      {
        if (model.StartsWith("publishers/")
            || model.StartsWith("projects/")
            || model.StartsWith("models/"))
        {
          return model;
        }
        else if (model.Contains("/"))
        {
#if NETSTANDARD2_0
          string[] parts = model.Split(new[] { '/' }, 2, StringSplitOptions.RemoveEmptyEntries);
#else
          string[] parts = model.Split('/', 2, StringSplitOptions.RemoveEmptyEntries);
#endif
          return string.Format("publishers/{0}/models/{1}", parts[0], parts[1]);
        }
        else
        {
          return "publishers/google/models/" + model;
        }
      }
      else
      {
        if (model.StartsWith("models/") || model.StartsWith("tunedModels/"))
        {
          return model;
        }
        else
        {
          return "models/" + model;
        }
      }
    }

    /// <summary>
    /// Determines the appropriate models URL based on the API client type and whether base models are
    /// requested.
    /// </summary>
    /// <param name="apiClient">The API client to use for transformation.</param>
    /// <param name="baseModels">True if base models are requested, false otherwise.</param>
    /// <returns>The transformed model name</returns>
    internal static string TModelsUrl(ApiClient apiClient, object? baseModels)
    {
      bool queryBase = true;
      if (baseModels is JsonValue val)
      {
        queryBase = val.GetValue<bool>();
      }
      if (queryBase)
      {
        return apiClient.VertexAI ? "publishers/google/models" : "models";
      }
      else
      {
        return apiClient.VertexAI ? "models" : "tunedModels";
      }
    }

    /// <summary>
    /// Transforms an object to a list of Content for the API.
    /// </summary>
    /// <param name="contents">The object to transform, can be a string, Content, or List&lt;Content&gt;</param>
    /// <returns>The transformed list of Content</returns>
    /// <exception cref="ArgumentException">If the object is not a supported type</exception>
    internal static List<Content>? TContents(object? contents)
    {
      if (contents == null)
      {
        return null;
      }
      if (contents is string contentString)
      {
        Content content = new Content();
        content.Role = "user";
        Part part = new Part();
        part.Text = contentString;
        content.Parts = new List<Part> { part };
        return new List<Content> { content };
      }
      else if (contents is Content singleContent)
      {
        return new List<Content> { singleContent };
      }
      else if (contents is List<Content> contentList)
      {
        return contentList;
      }
      else if (contents is JsonObject jsonObject)
      {
        return JsonSerializer.Deserialize(jsonObject.ToString(), JsonConfig.TypeInfo<List<Content>>());
      }
      else if (contents is JsonNode jsonNode)
      {
        return JsonSerializer.Deserialize(jsonNode.ToString(), JsonConfig.TypeInfo<List<Content>>());
      }

      throw new ArgumentException($"Unsupported contents type: {contents.GetType()}");
    }

    /// <summary>
    /// Transforms an object to a Content for the API.
    /// </summary>
    /// <param name="content">The object to transform, can be a string or Content</param>
    /// <returns>The transformed Content</returns>
    /// <exception cref="ArgumentException">If the object is not a supported type</exception>
    internal static Content? TContent(object content)
    {
      if (content == null)
      {
        return null;
      }
      else if (content is string contentString)
      {
        Content contentObject = new Content();
        contentObject.Role = "user";
        Part part = new Part();
        part.Text = contentString;
        contentObject.Parts = new List<Part> { part };
        return contentObject;
      }
      else if (content is Content singleContent)
      {
        return singleContent;
      }
      else if (content is JsonObject jsonObject)
      {
        return JsonSerializer.Deserialize(jsonObject.ToString(), JsonConfig.TypeInfo<Content>());
      }

      throw new ArgumentException($"Unsupported content type: {content.GetType()}");
    }

    /// <summary>Transforms an object to a Schema for the API.</summary>
    /// <exception cref="ArgumentException">If the object is not a supported type.</exception>
    internal static Schema? TSchema(object origin)
    {
      if (origin == null)
      {
        return null;
      }
      else if (origin is Schema schema)
      {
        return ProcessSchema(schema);
      }
      else if (origin is JsonObject jsonObject)
      {
        Schema? deserializedSchema = JsonSerializer.Deserialize(jsonObject.ToString(), JsonConfig.TypeInfo<Schema>());
        return ProcessSchema(deserializedSchema);
      }
      else if (origin is JsonNode jsonNode)
      {
        Schema? deserializedSchema = JsonSerializer.Deserialize(jsonNode.ToString(), JsonConfig.TypeInfo<Schema>());
        return ProcessSchema(deserializedSchema);
      }
      else if (origin is string jsonString)
      {
        Schema? deserializedSchema = Schema.FromJson(jsonString);
        return ProcessSchema(deserializedSchema);
      }
      throw new ArgumentException($"Unsupported schema type: {origin.GetType()}");
    }

    /// <summary>Transforms a JSON schema object for the API, ensuring propertyOrdering is set when properties are present.</summary>
    internal static object? TJsonSchema(object? origin)
    {
      if (origin == null)
      {
        return null;
      }
      if (origin is Schema schema)
      {
        return ProcessSchema(schema);
      }
      if (origin is JsonNode jsonNode)
      {
        return ProcessJsonNode(jsonNode);
      }
      if (origin is string jsonString)
      {
        try
        {
          var node = JsonNode.Parse(jsonString);
          return ProcessJsonNode(node);
        }
        catch
        {
          return origin;
        }
      }
      return origin;
    }

    internal static Schema? ProcessSchema(Schema? schema, HashSet<object>? visited = null)
    {
      if (schema == null)
      {
        return null;
      }

      visited ??= new HashSet<object>();
      if (!visited.Add(schema))
      {
        return schema; // Already visited, prevent infinite loop
      }

      if (schema.Properties != null && schema.Properties.Count > 0)
      {
        foreach (var subSchema in schema.Properties.Values)
        {
          ProcessSchema(subSchema, visited);
        }

        if (schema.Properties.Count > 1 && (schema.PropertyOrdering == null || schema.PropertyOrdering.Count == 0))
        {
          schema.PropertyOrdering = new List<string>(schema.Properties.Keys);
        }
      }

      if (schema.Items != null)
      {
        ProcessSchema(schema.Items, visited);
      }

      if (schema.AnyOf != null)
      {
        foreach (var subSchema in schema.AnyOf)
        {
          ProcessSchema(subSchema, visited);
        }
      }

      if (schema.Defs != null)
      {
        foreach (var subSchema in schema.Defs.Values)
        {
          ProcessSchema(subSchema, visited);
        }
      }

      return schema;
    }

    internal static JsonNode CreateStringNode(string value)
    {
      return JsonSerializer.SerializeToNode(value, JsonConfig.TypeInfo<string>())!;
    }

    internal static JsonNode? ProcessJsonNode(JsonNode? node, HashSet<object>? visited = null)
    {
      if (node == null)
      {
        return null;
      }

      visited ??= new HashSet<object>();
      if (!visited.Add(node))
      {
        return node; // Already visited, prevent infinite loop
      }

      if (node is JsonObject obj)
      {
        if (obj["properties"] is JsonObject props)
        {
          foreach (var kvp in props)
          {
            ProcessJsonNode(kvp.Value, visited);
          }

          if (props.Count > 1 && obj["propertyOrdering"] == null && obj["property_ordering"] == null)
          {
            var ordering = new JsonArray();
            foreach (var kvp in props)
            {
              ordering.Add(CreateStringNode(kvp.Key));
            }
            obj["propertyOrdering"] = ordering;
          }
        }

        if (obj["items"] != null)
        {
          ProcessJsonNode(obj["items"], visited);
        }

        if (obj["anyOf"] is JsonArray anyOf)
        {
          foreach (var item in anyOf)
          {
            ProcessJsonNode(item, visited);
          }
        }

        if (obj["oneOf"] is JsonArray oneOf)
        {
          foreach (var item in oneOf)
          {
            ProcessJsonNode(item, visited);
          }
        }

        if (obj["$defs"] is JsonObject defs1)
        {
          foreach (var def in defs1)
          {
            ProcessJsonNode(def.Value, visited);
          }
        }

        if (obj["defs"] is JsonObject defs2)
        {
          foreach (var def in defs2)
          {
            ProcessJsonNode(def.Value, visited);
          }
        }
      }
      else if (node is JsonArray arr)
      {
        foreach (var item in arr)
        {
          ProcessJsonNode(item, visited);
        }
      }

      return node;
    }


    internal static SpeechConfig? TSpeechConfig(object speechConfig)
    {
      if (speechConfig == null)
      {
        return null;
      }
      else if (speechConfig is string speechConfigString)
      {
        return null;
      }
      else if (speechConfig is SpeechConfig config)
      {
        return config;
      }
      else if (speechConfig is JsonObject jsonObject)
      {
        return JsonSerializer.Deserialize(jsonObject.ToString(), JsonConfig.TypeInfo<SpeechConfig>());
      }

      throw new ArgumentException($"Unsupported speechConfig type:{speechConfig.GetType()}");
    }

    /// <summary>Transforms an object to a list of Tools for the API.</summary>
    /// <exception cref="ArgumentException">If the object is not a supported type.</exception>
    internal static List<Tool>? TTools(object origin)
    {
      if (origin == null)
      {
        return null;
      }
      else if (origin is List<Tool> tools)
      {
        List<Tool> transformedTools = new List<Tool>();
        foreach (Tool tool in tools)
        {
          transformedTools.Add(TTool(tool)!);
        }
        return transformedTools;
      }
      else if (origin is JsonArray jsonArray)
      {
        List<Tool> toolList = new List<Tool>();
        foreach (JsonNode? toolNode in jsonArray)
        {
          if (toolNode != null)
          {
            toolList.Add(TTool(toolNode)!);
          }
        }
        return toolList;
      }
      else if (origin is JsonNode jsonNode)
      {
        return JsonSerializer.Deserialize(jsonNode.ToJsonString(), JsonConfig.TypeInfo<List<Tool>>());
      }

      throw new ArgumentException($"Unsupported tools type: {origin.GetType()}");
    }

    /// <summary>Transforms an object to a Tool for the API.</summary>
    /// <exception cref="ArgumentException">If the object is not a supported type.</exception>
    internal static Tool? TTool(object origin)
    {
      if (origin == null)
      {
        return null;
      }
      else if (origin is Tool tool)
      {
        return tool;
      }
      else if (origin is JsonNode jsonNode)
      {
        return JsonSerializer.Deserialize(jsonNode.ToJsonString(), JsonConfig.TypeInfo<Tool>());
      }
      throw new ArgumentException($"Unsupported tool type: {origin.GetType()}");
    }

    /// <summary>Dummy Blobs transformer.</summary>
    internal static JsonArray TBlobs(object origin)
    {
      JsonNode inputNode;

      if (origin is not JsonNode)
      {
        inputNode = JsonNode.Parse(JsonSerializer.Serialize(origin, JsonConfig.InternalSerializerOptions.GetTypeInfo(origin.GetType())!))!;
      }
      else
      {
        inputNode = (JsonNode)origin;
      }

      if (inputNode is JsonArray existingArray)
      {
        return existingArray;
      }

      JsonArray arrayNode = new JsonArray();
      arrayNode.Add(JsonNode.Parse(JsonSerializer.Serialize(TBlob(origin), JsonConfig.TypeInfo<Blob>())));
      return arrayNode;
    }

    internal static Blob TBlob(object blob)
    {
      if (blob is JsonObject jsonObject)
      {
        blob = JsonSerializer.Deserialize(jsonObject.ToString(), JsonConfig.TypeInfo<Blob>());
      }

      if (blob is Blob b)
      {
        return b;
      }
      else
      {
        throw new ArgumentException($"Unsupported blob type: {blob.GetType()}");
      }
    }

    /// <summary>
    /// Transforms a blob to an image blob, validating its mime type.
    /// </summary>
    /// <param name="blob">The object to transform, can be a Blob or a dictionary.</param>
    /// <returns>The transformed Blob if it is an image.</returns>
    /// <exception cref="ArgumentException">If the blob is not an image.</exception>
    internal static Blob TImageBlob(object blob)
    {
      Blob transformedBlob = TBlob(blob);
      if (!string.IsNullOrEmpty(transformedBlob.MimeType)
          && transformedBlob.MimeType.StartsWith("image/"))
      {
        return transformedBlob;
      }
      throw new ArgumentException(
          $"Unsupported mime type for image blob: {transformedBlob.MimeType ?? "null"}");
    }

    /// <summary>
    /// Transforms a blob to an audio blob, validating its mime type.
    /// </summary>
    /// <param name="blob">The object to transform, can be a Blob or a dictionary.</param>
    /// <returns>The transformed Blob if it is an audio.</returns>
    /// <exception cref="ArgumentException">If the blob is not an audio.</exception>
    internal static Blob TAudioBlob(object blob)
    {
      Blob transformedBlob = TBlob(blob);
      if (!string.IsNullOrEmpty(transformedBlob.MimeType)
          && transformedBlob.MimeType.StartsWith("audio/"))
      {
        return transformedBlob;
      }
      throw new ArgumentException(
          $"Unsupported mime type for audio blob: {transformedBlob.MimeType ?? "null"}");
    }

    /// <summary>Dummy bytes transformer.</summary>
    internal static object TBytes(object origin)
    {
      // TODO(b/389133914): Remove dummy bytes converter.
      return origin;
    }

    /// <summary>Transforms a list models response object to a list of models.</summary>
    internal static JsonArray TExtractModels(JsonNode models)
    {
      if (models == null)
      {
        return new JsonArray();
      }
      if (models is JsonObject modelsObj)
      {
        if (modelsObj.ContainsKey("models"))
        {
          return (JsonArray)modelsObj["models"]!;
        }
        if (modelsObj.ContainsKey("tunedModels"))
        {
          return (JsonArray)modelsObj["tunedModels"]!;
        }
        if (modelsObj.ContainsKey("publisherModels"))
        {
          return (JsonArray)modelsObj["publisherModels"]!;
        }
      }
      return new JsonArray();
    }

    /// <summary>Transforms an object to a cached content name for the API.</summary>
    internal static string? TCachedContentName(ApiClient apiClient, object origin)
    {
      if (origin == null)
      {
        return null;
      }
      else if (origin is string strOrigin)
      {
        return GetResourceName(apiClient, strOrigin, "cachedContents");
      }
      else if (origin is JsonNode jsonNode)
      {
        string cachedContentName = jsonNode.ToString();
        cachedContentName = cachedContentName.Replace("\"", "");
        return GetResourceName(apiClient, cachedContentName, "cachedContents");
      }

      throw new ArgumentException(
          $"Unsupported cached content name type: {origin.GetType()}");
    }

    /// <summary>Transforms an object to a list of Content for the embedding API.</summary>
    internal static List<object>? TContentsForEmbed(ApiClient apiClient, object origin)
    {
      if (origin == null)
      {
        return null;
      }

      List<Content>? contents;
      if (origin is List<Content> contentList)
      {
        contents = contentList;
      }
      else if (origin is JsonNode jsonNode)
      {
        contents = JsonSerializer.Deserialize(jsonNode.ToJsonString(), JsonConfig.TypeInfo<List<Content>>());
      }
      else
      {
        throw new ArgumentException($"Unsupported contents type: {origin.GetType()}");
      }

      List<object> result = new List<object>();
      if (contents != null)
      {
        foreach (Content content in contents)
        {
          if (!apiClient.VertexAI)
          {
            result.Add(content);
          }
          else
          {
            if (content.Parts != null)
            {
              foreach (Part part in content.Parts)
              {
                if (part.Text != null)
                {
                  result.Add(part.Text);
                }
              }
            }
          }
        }
      }
      return result;
    }

    /// <summary>
    /// Transforms a model name to the correct format for the Caches API.
    /// </summary>
    /// <param name="apiClient">The API client to use for transformation</param>
    /// <param name="origin">The model name to transform, can be a string or JsonNode</param>
    /// <returns>The transformed model name, or null if the input is null</returns>
    /// <exception cref="ArgumentException">If the object is not a supported type</exception>
    internal static string? TCachesModel(ApiClient apiClient, object origin)
    {
      string? model = TModel(apiClient, origin);
      if (model == null)
      {
        return null;
      }

      if (apiClient.VertexAI)
      {
        if (model.StartsWith("publishers/"))
        {
          // Vertex caches only support model names starting with projects.
          return string.Format(
              "projects/{0}/locations/{1}/{2}", apiClient.Project, apiClient.Location, model);
        }
        else if (model.StartsWith("models/"))
        {
          return string.Format(
              "projects/{0}/locations/{1}/publishers/google/{2}",
              apiClient.Project, apiClient.Location, model);
        }
      }
      return model;
    }

    internal static string? TFileName(object? origin)
    {
      string? name = null;

      if (origin is string strName)
      {
        name = strName;
      }
      else if (origin == null)
      {
        return null;
      }
      else if (origin is JsonNode jsonNode)
      {
        name = jsonNode.ToString();
        name = name.Replace("\"", "");
      }
      else
      {
        throw new ArgumentException($"Unsupported file name type: {origin.GetType()}");
      }

      if (name.StartsWith("https://"))
      {
#if NET
        string suffix = name.Split("files/")[1];
#else
        string suffix = name.Split(new[] { "files/" }, StringSplitOptions.None)[1];
#endif
        Match match = Regex.Match(suffix, "[a-z0-9]+");
        if (match.Success)
        {
          name = match.Value;
        }
        else
        {
          throw new ArgumentException($"Could not extract file name from {name}");
        }
      }
      else if (name.StartsWith("files/"))
      {
        name = name.Substring("files/".Length);
      }

      if (string.IsNullOrEmpty(name))
      {
        throw new ArgumentException($"Invalid file name: {name}");
      }
      Common.ValidateUrlPathParameter("file", name);
      if (name.IndexOf('/') >= 0 || name.IndexOf('%') >= 0 || name.IndexOf(':') >= 0)
      {
        throw new ArgumentException($"Invalid file name: {name}");
      }

      return name;
    }

    internal static bool TIsVertexEmbedContentModel(string model)
    {
      return GetModelId(model).Contains("gemini") || TIsVertexMaasModel(model);
    }

    internal static bool TIsVertexMaasModel(string model)
    {
      return GetModelId(model).Contains("maas");
    }

    /// <summary>Formats a resource name given the resource name and resource prefix.</summary>
    internal static string GetResourceName(
        ApiClient apiClient, string resourceName, string resourcePrefix)
    {
      if (apiClient.VertexAI)
      {
        if (resourceName.StartsWith("projects/"))
        {
          return resourceName;
        }
        else if (resourceName.StartsWith("locations/"))
        {
          return string.Format("projects/{0}/{1}", apiClient.Project, resourceName);
        }
        else if (resourceName.StartsWith(resourcePrefix + "/"))
        {
          return string.Format(
              "projects/{0}/locations/{1}/{2}", apiClient.Project, apiClient.Location, resourceName);
        }
        else
        {
          return string.Format(
              "projects/{0}/locations/{1}/{2}/{3}",
              apiClient.Project, apiClient.Location, resourcePrefix, resourceName);
        }
      }
      else
      {
        if (resourceName.StartsWith(resourcePrefix + "/"))
        {
          return resourceName;
        }
        else
        {
          return string.Format("{0}/{1}", resourcePrefix, resourceName);
        }
      }
    }

    internal static JsonNode TTuningJobStatus(JsonNode origin)
    {
      string? status = origin.GetValue<string>();
      switch (status)
      {
        case "ACTIVE":
          return CreateStringNode("JOB_STATE_SUCCEEDED");
        case "CREATING":
          return CreateStringNode("JOB_STATE_RUNNING");
        case "FAILED":
          return CreateStringNode("JOB_STATE_FAILED");
        case "STATE_UNSPECIFIED":
          return CreateStringNode("JOB_STATE_UNSPECIFIED");
        default:
          return origin;
      }
    }

    internal static JsonNode TBatchJobName(ApiClient apiClient, JsonNode origin)
    {
      string nameStr = origin.ToString().Replace("\"", "");
      if (!apiClient.VertexAI)
      {
        Regex mldevRegex = new Regex(@"batches/[^/]+$");
        if (mldevRegex.IsMatch(nameStr))
        {
          return CreateStringNode(nameStr.Split('/').Last());
        }
        else
        {
          throw new ArgumentException($"Invalid batch job name: {nameStr}.");
        }
      }

      Regex vertexRegex = new Regex(@"^projects/[^/]+/locations/[^/]+/batchPredictionJobs/[^/]+$");
      nameStr = GetResourceName(apiClient, nameStr, "batchPredictionJobs");
      if (vertexRegex.IsMatch(nameStr))
      {
        return CreateStringNode(nameStr.Split('/').Last());
      }
      else if (nameStr.All(char.IsDigit))
      {
        return CreateStringNode(nameStr);
      }
      else
      {
        throw new ArgumentException($"Invalid batch job name: {nameStr}.");
      }
    }

    internal static JsonNode TBatchJobSource(JsonNode origin)
    {
      return origin;
    }

    internal static JsonNode TBatchJobDestination(JsonNode origin)
    {
      return origin;
    }

    internal static JsonNode TJobState(JsonNode origin)
    {
      string? stateStr = origin.GetValue<string>();
      switch (stateStr)
      {
        case "BATCH_STATE_UNSPECIFIED":
          return CreateStringNode("JOB_STATE_UNSPECIFIED");
        case "BATCH_STATE_PENDING":
          return CreateStringNode("JOB_STATE_PENDING");
        case "BATCH_STATE_RUNNING":
          return CreateStringNode("JOB_STATE_RUNNING");
        case "BATCH_STATE_SUCCEEDED":
          return CreateStringNode("JOB_STATE_SUCCEEDED");
        case "BATCH_STATE_FAILED":
          return CreateStringNode("JOB_STATE_FAILED");
        case "BATCH_STATE_CANCELLED":
          return CreateStringNode("JOB_STATE_CANCELLED");
        case "BATCH_STATE_EXPIRED":
          return CreateStringNode("JOB_STATE_EXPIRED");
        default:
          return origin;
      }
    }

    internal static JsonNode TRecvBatchJobDestination(JsonNode origin)
    {
      return origin;
    }

    /// <summary>
    /// Transforms a SpeechConfig object for the live API, validating it.
    /// </summary>
    /// <param name="origin">The object to transform, can be a SpeechConfig or a JsonNode.</param>
    /// <returns>The transformed SpeechConfig.</returns>
    /// <exception cref="ArgumentException">If the object is not a supported type.</exception>
    /// <exception cref="NotSupportedException">If multiSpeakerVoiceConfig is present (as it's not supported in the live API).</exception>
    internal static SpeechConfig? TLiveSpeechConfig(object origin)
    {
      SpeechConfig? speechConfig;
      if (origin == null)
      {
        return null;
      }
      else if (origin is SpeechConfig config)
      {
        speechConfig = config;
      }
      else if (origin is JsonNode jsonNode)
      {
        speechConfig = JsonSerializer.Deserialize(jsonNode.ToJsonString(), JsonConfig.TypeInfo<SpeechConfig>());
      }
      else
      {
        throw new ArgumentException($"Unsupported speechConfig type: {origin.GetType()}");
      }

      if (speechConfig?.MultiSpeakerVoiceConfig != null)
      {
        throw new NotSupportedException("multiSpeakerVoiceConfig parameter is not supported in the live API.");
      }

      return speechConfig;
    }

    private static string GetModelId(string model)
    {
      int lastSlash = model.LastIndexOf('/');
      return lastSlash >= 0 ? model.Substring(lastSlash + 1) : model;
    }
  }
}
