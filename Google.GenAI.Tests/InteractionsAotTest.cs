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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json.Serialization;

using Google.GenAI.Interactions.Models.Components;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests
{
  /// <summary>
  /// Verifies that the Interactions APIs (Google.GenAI.Interactions) are Native AOT compatible, like the
  /// rest of Google.GenAI.
  /// </summary>
  /// <remarks>
  /// verify_aot.sh publishes Google.GenAI.Tests/AotTestApp with Native AOT, roots the whole
  /// assembly and fails on any trim or AOT warning. These tests catch the gaps that publish can't:
  /// members that opt out of the analysis with RequiresUnreferencedCode/RequiresDynamicCode, and
  /// models without source-generated JSON metadata, which only fail at run time. The test project
  /// disables reflection-based System.Text.Json serialization, as Native AOT does.
  ///
  /// Kept out of the public export (Google.GenAI.Tests/Interactions* in common.bara.sky), because the
  /// Interactions APIs are not public yet.
  /// </remarks>
  [TestClass]
  public class InteractionsAotTest
  {
    private const string InteractionsModelsNamespace = "Google.GenAI.Interactions.Models";

    private const BindingFlags AllDeclaredMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly string[] AotIncompatibleAttributes =
    {
      "RequiresUnreferencedCodeAttribute",
      "RequiresDynamicCodeAttribute",
      "RequiresAssemblyFilesAttribute",
    };

    // Hand-written resumable upload response envelope (HTTP metadata + parsed files).
    private static readonly HashSet<Type> NotJsonSerialized = new()
    {
      typeof(UploadEnvironmentFileResponse),
    };

    // Operation request/response wrappers hold path, query, header and security parameters, the
    // body and the HTTP metadata; only the body is JSON-serialized.
    private static readonly string[] OperationParameterAttributes =
    {
      "PathParamAttribute",
      "QueryParamAttribute",
      "HeaderParamAttribute",
      "RequestBodyAttribute",
      "SecurityParamAttribute",
    };

    private static Assembly GenAIAssembly => typeof(Client).Assembly;

    [TestMethod]
    public void Assembly_HasNoMembersRequiringUnreferencedOrDynamicCode()
    {
      RequireNet8Build();

      var annotated = new List<string>();
      foreach (Type type in GenAIAssembly.GetTypes())
      {
        if (HasAotIncompatibleAttribute(type))
        {
          annotated.Add(type.FullName!);
        }
        annotated.AddRange(type.GetMembers(AllDeclaredMembers)
            .Where(HasAotIncompatibleAttribute)
            .Select(member => $"{type.FullName}.{member.Name}"));
      }

      Assert.AreEqual(0, annotated.Count,
          "Google.GenAI is Native AOT compatible; these members opt out of the trim/AOT analysis:\n"
          + string.Join("\n", annotated.OrderBy(name => name, StringComparer.Ordinal)));
    }

    [TestMethod]
    public void InteractionsModels_HaveSourceGeneratedJsonMetadata()
    {
      Type[] exported = GenAIAssembly.GetExportedTypes();
      HashSet<Type> unionTags = UnionTags(exported);
      List<Type> models = exported
          .Where(type => IsJsonModel(type) && !unionTags.Contains(type) && !NotJsonSerialized.Contains(type)
              && !IsOperationWrapper(type) && !IsOperationOptions(type))
          .ToList();
      Assert.IsTrue(models.Count > 0, $"Found no models in {InteractionsModelsNamespace}; update this test if they moved.");

      var missing = new List<string>();
      foreach (Type model in models)
      {
        try
        {
          JsonOptions.SerializerOptions.GetTypeInfo(model);
        }
        catch (NotSupportedException e)
        {
          missing.Add($"{model.FullName}: {e.Message}");
        }
      }

      Assert.AreEqual(0, missing.Count,
          $"{missing.Count} of {models.Count} Interactions models have no source-generated JSON metadata:\n"
          + string.Join("\n", missing));
    }

    private static void RequireNet8Build()
    {
      string? framework = GenAIAssembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
      if (framework == null || !framework.StartsWith(".NETCoreApp", StringComparison.Ordinal))
      {
        // The trim/AOT attributes only exist in the net8.0 build, which is the AOT-compatible one.
        Assert.Inconclusive($"Google.GenAI was built for {framework}; the AOT annotations are net8.0 only.");
      }
    }

    private static bool HasAotIncompatibleAttribute(MemberInfo member) =>
        member.GetCustomAttributes(inherit: false).Any(a => AotIncompatibleAttributes.Contains(a.GetType().Name));

    // A union's Type property holds which member is set; the union's converter reads and writes
    // the members, never the tag.
    private static HashSet<Type> UnionTags(IEnumerable<Type> types) =>
        types
            .Where(type => type.GetCustomAttributes(inherit: false)
                .Any(a => a.GetType().Name.EndsWith("UnionConverterAttribute", StringComparison.Ordinal)))
            .Select(union => union.GetProperty("Type")?.PropertyType)
            .OfType<Type>()
            .ToHashSet();

    private static bool IsOperationWrapper(Type type) =>
        type == typeof(HTTPMetadata)
        || (type.Namespace == typeof(GetAgentResponse).Namespace
            && type.GetProperties().Any(property => property.PropertyType == typeof(HTTPMetadata)))
        || type.GetProperties().Any(property => property.GetCustomAttributes(inherit: false)
            .Any(a => OperationParameterAttributes.Contains(a.GetType().Name)));

    // Operation options hold a call's optional parameters and its retry configuration; the
    // operation copies them into its request wrapper and never serializes the options object.
    private static bool IsOperationOptions(Type type) =>
        type.Namespace == typeof(GetAgentResponse).Namespace
        && type.Name.EndsWith("Options", StringComparison.Ordinal)
        && type.GetProperty("RetryConfig")?.PropertyType == typeof(Google.GenAI.Interactions.Utils.Retries.RetryConfig);

    private static bool IsJsonModel(Type type) =>
        (type.Namespace ?? "").StartsWith(InteractionsModelsNamespace + ".", StringComparison.Ordinal)
        && !type.IsInterface
        && !type.IsGenericTypeDefinition
        && !(type.IsAbstract && type.IsSealed)
        && !typeof(Exception).IsAssignableFrom(type)
        && !typeof(Attribute).IsAssignableFrom(type)
        && !typeof(JsonConverter).IsAssignableFrom(type)
        && !typeof(Delegate).IsAssignableFrom(type);
  }
}
