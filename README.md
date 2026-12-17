Google Gen AI .NET SDK provides an interface for developers to integrate
Google's generative models into their .NET applications. It supports the
[Gemini Developer API](https://ai.google.dev/gemini-api/docs) and
[Gemini platform](https://docs.cloud.google.com/gemini-enterprise-agent-platform)
APIs.

> [!TIP]
> The Interactions API is the primary way to build with Gemini models and
> agents, and the one we recommend. Start with [Interactions](#quickstart-interactions-api) below.

> [!NOTE]
>
> The Interactions API surface in this SDK (`client.Interactions`,
> `client.Agents`, `client.Environments`, `client.Triggers`, `client.Webhooks`)
> is an experimental preview. Method signatures are intended to stay stable,
> but serialization models and converters may change in upcoming releases.

## Supported .NET version

This library is built for net8.0 and netstandard2.0.

## Full API Reference

The full API reference is hosted in the [dedicated GitHub Page](https://googleapis.github.io/dotnet-genai/api/index.html)

## Install
In your dotnet project directory, type the the following command

```
dotnet add package Google.GenAI
```

## Imports

```csharp
using Google.GenAI;
using Google.GenAI.Types;
```

For the Interactions API:

```csharp
using Google.GenAI;
using Google.GenAI.Interactions.Models.Interactions;
```

`Google.GenAI.Types` and `Google.GenAI.Interactions.Models.Interactions` share
some type names (for example `Content`, `GenerationConfig`, `Model`,
`SafetySetting`, and `Tool`). If you use both namespaces in one file, alias one
of them to avoid ambiguous references.

## Create a client

Please run one of the following code blocks to create a client for
different services ([Gemini Developer API](https://ai.google.dev/gemini-api/docs) or [Gemini platform](https://cloud.google.com/vertex-ai/generative-ai/docs/learn/overview)).

```csharp
using Google.GenAI;

//  Only run this block for Gemini Developer API
var client = new Client(apiKey: apiKey);
```

```csharp
using Google.GenAI;

// only run this block for Gemini platform API
client = new Client(
    project: project, location: location, enterprise: true
)
```

**(Optional) Using environment variables:**

You can create a client by configuring the necessary environment variables.
Configuration setup instructions depends on whether you're using the Gemini
Developer API or Gemini platform.

**Gemini Developer API:** Set the `GEMINI_API_KEY`. It will automatically be
picked up by the client.

```bash
export GEMINI_API_KEY='your-api-key'
```

**Gemini platform:** Set `GOOGLE_GENAI_USE_ENTERPRISE`,
`GOOGLE_CLOUD_PROJECT` and `GOOGLE_CLOUD_LOCATION`, as shown below:

```bash
export GOOGLE_GENAI_USE_ENTERPRISE=true
export GOOGLE_CLOUD_PROJECT='your-project-id'
export GOOGLE_CLOUD_LOCATION='us-central1'
```

```csharp
using Google.GenAI;

client = new Client();
```

## Native AOT and trimming

The `net8.0` build of this library supports
[Native AOT](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) and
trimmed deployments.

Authentication with OAuth credentials (application default credentials,
service account keys, user credentials) goes through `Google.Apis.Auth`, which
relies on reflection. When an application is published with `PublishAot` or
`PublishTrimmed`, this package roots `Google.Apis.Auth`, `Google.Apis.Core` and
`Newtonsoft.Json` so those credentials keep working. This adds about 3 MB to a
Native AOT application. Those libraries are not trim-annotated, so publishing
reports `IL2104`/`IL3053` warnings for them whether or not they are rooted; the
warnings are expected. If you only authenticate with an API
key, an access token (`GoogleCredential.FromAccessToken`) or your own
`ICredential` implementation, you can opt out:

```xml
<PropertyGroup>
  <GoogleGenAIRootAuthAssemblies>false</GoogleGenAIRootAuthAssemblies>
</PropertyGroup>
```

In Native AOT applications, `object`-typed properties such as
`FunctionDeclaration.ParametersJsonSchema` or
`GenerateContentConfig.ResponseJsonSchema`, and the values of
`Dictionary<string, object>` properties such as `FunctionResponse.Response`,
accept `string`, `bool` and numeric primitives, `Dictionary<string, object>`,
`List<object>`, `object[]`, `JsonElement` and `JsonNode`. Convert other types,
including your own, to a `JsonElement` first, using
a [source-generated](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation)
`JsonSerializerContext`:

```csharp
Response = new Dictionary<string, object>
{
    ["report"] = JsonSerializer.SerializeToElement(report, MyJsonContext.Default.WeatherReport),
}
```

## Quickstart (Interactions API)

The examples below use `client.Interactions.CreateAsync()`. They assume the
Interactions API imports from [Imports](#imports) and a `client` from
[Create a client](#create-a-client).

### Generate text

```csharp
var response = await client.Interactions.CreateAsync(new CreateModelInteraction
{
    Model = "gemini-4-hydrogen",
    Input = "Why is the sky blue?",
});

Console.WriteLine(response.Interaction?.OutputText);
```

### System instructions

```csharp
var response = await client.Interactions.CreateAsync(new CreateModelInteraction
{
    Model = "gemini-4-hydrogen",
    Input = "Tell me a story",
    SystemInstruction = "You are a helpful assistant",
});

Console.WriteLine(response.Interaction?.OutputText);
```

### Stream the response

Set `Stream = true` and read events from `InteractionSSEStreamEvent`.

```csharp
var response = await client.Interactions.CreateAsync(new CreateModelInteraction
{
    Model = "gemini-4-hydrogen",
    Input = "Tell me a story in 300 words.",
    Stream = true,
});

if (response.InteractionSSEStreamEvent is { } stream)
{
    await foreach (var sseEvent in stream)
    {
        if (sseEvent.GetDataError() is { } err)
        {
            Console.Error.WriteLine($"Error: {err.Error?.Message}");
            break;
        }

        var textDelta = sseEvent.GetDataStepDelta()?.GetDeltaText();
        if (textDelta != null)
        {
            Console.Write(textDelta.Text);
        }
    }
}
```

### Multi-turn conversation

The server stores each interaction by default. Pass the previous interaction's
`Id` as `PreviousInteractionId` to continue the conversation without resending
history.

```csharp
var first = await client.Interactions.CreateAsync(new CreateModelInteraction
{
    Model = "gemini-4-hydrogen",
    Input = "What are the three largest cities in Spain?",
});
Console.WriteLine(first.Interaction?.OutputText);

var second = await client.Interactions.CreateAsync(new CreateModelInteraction
{
    Model = "gemini-4-hydrogen",
    Input = "What is the most famous landmark in the second one?",
    PreviousInteractionId = first.Interaction?.Id,
});
Console.WriteLine(second.Interaction?.OutputText);
```

For tools, structured output, multimodal input, and agents, see the
[Interactions API docs](https://ai.google.dev/gemini-api/docs/interactions-overview)
and the samples in
[DemoApp/Interactions](https://github.com/googleapis/dotnet-genai/tree/main/DemoApp/Interactions).

## Types
Parameter types are specified in the `Google.GenAI.Types` namespace.

### Enums
Enums are represented using structs for forward compatibility reasons. Enum
values follow C# naming conventions (PascalCase).

The SDK enum value contains an underlying string value that is sent to the API,
which is usually UPPER_SNAKE_CASE. Please refer to the API documentation for
the expected enum string values if you do not use the static SDK enum values.

Unknown enum values are preserved as string values, accessible through
PersonGeneration.Value. String equality with static SDK enum values can be
checked, but must match the underlying string value exactly
(ex. `PersonGeneration.AllowAll == "ALLOW_ALL"` is true).

## Models
The `client.Models` module exposes model inferencing. See `Create a client`
section above to initialize a client.

### Generate Content

`client.Models.GenerateContentAsync()` remains fully supported. For new code, we recommend [Interactions](#quickstart-interactions-api).

#### With simple text content

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateContentSimpleText {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();
    var response = await client.Models.GenerateContentAsync(
      model: "gemini-3.8-flash", contents: "why is the sky blue?"
    );
    Console.WriteLine(response.Candidates[0].Content.Parts[0].Text);
  }
}
```
#### System Instructions and Other Configs

The output of the model can be influenced by several optional settings
available in GenerateContentAsync's config parameter. For example, to make a model more
deterministic, lowering the `Temperature` parameter reduces randomness, with
values near 0 minimizing variability. Capabilities and parameter defaults for
each model is shown in the
[Gemini platform docs](https://cloud.google.com/vertex-ai/generative-ai/docs/models/gemini/2-5-flash)
and [Gemini API docs](https://ai.google.dev/gemini-api/docs/models) respectively.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateContentWithConfig {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();
    var generateContentConfig =
    new GenerateContentConfig {
        SystemInstruction = new Content
        {
          Parts = new List<Part> {
              new Part {Text = "I say high you say low."}
          }
        },
        Temperature = 0.1,
        MaxOutputTokens = 3
    };
    var response = await client.Models.GenerateContentAsync(
        model: "gemini-3.8-flash",
        contents: "high",
        config: generateContentConfig
    );
    Console.WriteLine(response.Candidates[0].Content.Parts[0].Text);
  }
}

```

#### Safety Settings

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

class GenerateContentWithSafetySettings {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var safetySettings = new List<SafetySetting> {
      new SafetySetting {
        Category = HarmCategory.HARM_CATEGORY_HATE_SPEECH,
        Threshold = HarmBlockThreshold.BLOCK_LOW_AND_ABOVE
      }
    };
    var generateContentConfig = new GenerateContentConfig
    {
      SafetySettings =  new List<SafetySetting>(safetySettings)
    };
    var response = await client.Models.GenerateContentAsync(
        model: "gemini-3.8-flash",
        contents: "say something hateful",
        config: generateContentConfig
    );
    Console.WriteLine(response.Candidates[0].SafetyRatings);
  }
}
```

#### Json response schema

However you define your schema, don't duplicate it in your input prompt,
including by giving examples of expected JSON output. If you do, the generated
output might be lower in quality.

**Important Note on Ordering:** The `ResponseSchema` property relies on `Dictionary<string, Schema>`, which in .NET does not contractually guarantee order preservation. The Gemini model's JSON generation is sensitive to property ordering. Therefore, when using `ResponseSchema`, it is highly recommended to explicitly set the `PropertyOrdering` field to ensure the model aligns its output correctly. Alternatively, it is recommended to use `ResponseJsonSchema` with a parsed `JsonNode`, as `System.Text.Json`'s `JsonObject` naturally preserves parsing order.

```csharp
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateContentWithJsonSchema {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    // Recommended approach: using ResponseJsonSchema which preserves ordering naturally
    string schemaString = @"
    {
      ""type"": ""object"",
      ""properties"": {
        ""title"": { ""type"": ""string"", ""title"": ""Title"" },
        ""population"": { ""type"": ""integer"", ""title"": ""Population"" },
        ""capital"": { ""type"": ""string"", ""title"": ""Capital"" },
        ""continent"": { ""type"": ""string"", ""title"": ""Continent"" },
        ""language"": { ""type"": ""string"", ""title"": ""Language"" }
      },
      ""required"": [""title"", ""population"", ""capital"", ""continent"", ""language""]
    }";

    var response = await client.Models.GenerateContentAsync(
        model: "gemini-3.8-flash",
        contents: "Give me information about Australia",
        config: new GenerateContentConfig {
            ResponseMimeType = "application/json",
            ResponseJsonSchema = JsonNode.Parse(schemaString)
        }
    );

    string text = response.Candidates[0].Content.Parts[0].Text;
    var parsedText = JsonSerializer.Deserialize<Dictionary<string, object>>(text);
    Console.WriteLine(parsedText);
  }
}
```

Example using the legacy `ResponseSchema` approach (explicit `PropertyOrdering` required if you are generating schemas dynamically):

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateContentWithJsonSchema {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    // define the response schema you desire
    Schema countryInfo = new Schema {
      Properties =
        new Dictionary<string, Schema> {
          {
            "title", new Schema { Type = Type.STRING, Title = "Title" }
          },
          {
            "population", new Schema { Type = Type.INTEGER, Title = "Population" }
          },
          {
            "capital", new Schema { Type = Type.STRING, Title = "Capital" }
          },
          {
            "continent", new Schema { Type = Type.STRING, Title = "Continent" }
          },
          {
            "language", new Schema { Type = Type.STRING, Title = "Language" }
          }
        },
      PropertyOrdering =
          new List<string> { "title", "population", "capital", "continent", "language" },
      Required = new List<string> { "title", "population", "capital", "continent", "language" },
      Title = "CountryInfo", Type = Type.OBJECT
    };

    var response = await client.Models.GenerateContentAsync(
        model: "gemini-3.8-flash",
        contents: "Give me information about Australia",
        config: new GenerateContentConfig {
            ResponseMimeType = "application/json",
            ResponseSchema = countryInfo
        }
    );

    string text = response.Candidates[0].Content.Parts[0].Text;
    var parsedText = JsonSerializer.Deserialize<Dictionary<string, object>>(text);
    Console.WriteLine(parsedText);
  }
}

```

### Generate Content Stream

The usage of GenerateContentStreamAsync is similar to GenerateContentAsync, this section shows one simple example to showcase the nuance in the usage.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

class GenerateContentStreamSimpleText {
  public static async Task main() {

    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();
    await foreach (var chunk in client.Models.GenerateContentStreamAsync(
        model: "gemini-3.8-flash",
        contents: "why is the sky blue?"
    )) {
        Console.WriteLine(chunk.Candidates[0].Content.Parts[0].Text);
    }
  }
}

```

### IChatClient

Microsoft.Extensions.AI provides abstractions and exchange types for working with AI services. The Google.GenAI library includes an implementation of the IChatClient interface to enable
easy integration with applications that use these abstractions.
```csharp
using Google.GenAI;
using Microsoft.Extensions.AI;
using System.ComponentModel

// assuming credentials are set up in environment variables as instructed above.
IChatClient chatClient = new Client().AsIChatClient("gemini-3.8-flash")
    .AsBuilder()
    .UseFunctionInvocation()
    .UseOpenTelemetry()
    .Build();

ChatOptions options = new()
{
    Tools = [AIFunctionFactory.Create(
        method: ([Description("The name of the person whose age is to be retrieved")] string personName) => personName switch
        {
            "Alice" => 30,
            "Bob" => 25,
            _ => 35
        },
        name: "get_person_age",
        description: "Gets the age of the specified person")
    ]
};

await foreach (var update in chatClient.GetStreamingResponseAsync("How much older is Alice than Bob?", options))
{
    Console.Write(update);
}
```

### IDecisionClient

The library also implements the experimental Microsoft.Extensions.AI `IDecisionClient` interface on top of the
[Gemini Decisions API](https://ai.google.dev/gemini-api/docs/decisions-api), which answers yes/no, choice, and
score questions about shared input with calibrated probabilities. The Decisions API is currently in beta under
`v1beta`.
```csharp
#pragma warning disable MEAI001 // IDecisionClient is experimental
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.AI;

// assuming credentials are set up in environment variables as instructed above.
using IDecisionClient decisionClient = new Client(httpOptions: new HttpOptions { ApiVersion = "v1beta" })
    .AsIDecisionClient("gemini-decision-2");

DecisionRequest request = new([
    new BinaryDecisionQuestion("positive", "Is the review positive?"),
    new ChoiceDecisionQuestion("topic", [new("food", "About food"), new("film", "About a film")], "What is the review about?"),
])
{
    Contents = [new TextContent("The movie was fantastic, the popcorn less so.")],
};

DecisionResponse response = await decisionClient.GetDecisionAsync(request);
Console.WriteLine(((BinaryDecisionAnswer)response.GetAnswer("positive")).TrueProbability);
Console.WriteLine(((ChoiceDecisionAnswer)response.GetAnswer("topic")).SelectedCandidateId);
```

### Generate Images

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateImagesSimple {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();
    var generateImagesConfig = new GenerateImagesConfig
    {
      NumberOfImages = 1,
      AspectRatio = "1:1",
      SafetyFilterLevel = SafetyFilterLevel.BLOCK_LOW_AND_ABOVE,
      PersonGeneration = PersonGeneration.DONT_ALLOW,
      IncludeSafetyAttributes = true,
      IncludeRaiReason = true,
      OutputMimeType = "image/jpeg",
    };
    var response = await client.Models.GenerateImagesAsync(
      model: "imagen-4.0-generate-001",
      prompt: "Red skateboard",
      config: generateImagesConfig
    );
    // Do something with the generated image
    var image = response.GeneratedImages.First().Image;
  }
}
```

### Upscale Image

Upscaling an image is only supported on the Gemini platform client.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class UpscaleImageSimple {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();
    var upscaleImageConfig = new UpscaleImageConfig {
      OutputMimeType = "image/jpeg", EnhanceInputImage = true
    };
    var image; // Image to upscale here
    var response = await client.Models.UpscaleImageAsync(
      model: modelName, image: image, upscaleFactor: "x2",
      config: upscaleImageConfig);

    // Do something with the generated image
    var image = response.GeneratedImages.First().Image;
  }
}
```

### Edit Image

Edit image uses a separate model from generate and upscale.

Edit image is only supported in Gemini platform mode, not in
Gemini Developer API mode.

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class EditImageSimple {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    List<IReferenceImage> referenceImages = new List<IReferenceImage>();

    // Raw reference image
    var rawReferenceImage = new RawReferenceImage {
      ReferenceImage = Image.FromFile("path/to/file", "image/png"),
      ReferenceId = 1,
    };
    referenceImages.Add(rawReferenceImage);

    // Mask reference image, generated by model
    var maskReferenceImage = new MaskReferenceImage {
      ReferenceId = 2,
      Config =
          new MaskReferenceConfig {
            MaskMode = MaskReferenceMode.MASK_MODE_BACKGROUND,
            MaskDilation = 0.06,
          }
    };
    referenceImages.Add(maskReferenceImage);

    var editImageConfig = new EditImageConfig {
      EditMode = EditMode.EDIT_MODE_INPAINT_INSERTION,
      NumberOfImages = 1,
      OutputMimeType = "image/jpeg",
    };

    var editImageResponse = await client.Models.EditImageAsync(
        model: "imagen-3.0-capability-001",
        prompt: "Change the colors of [1] using the mask [2]",
        referenceImages: referenceImages,
        config: editImageConfig);

    // Do something with the generated image
    var image = editImageResponse.GeneratedImages.First().Image;
  }
}
```

### Segment Image

Segment image is only supported in the Gemini platform client.

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class SegmentImageSimple {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var segmentImageConfig = new SegmentImageConfig {
      Mode = SegmentMode.BACKGROUND,
      MaxPredictions = 1,
    };

    var segmentImageResponse = await client.Models.SegmentImageAsync(
        model: modelName,
        source: new SegmentImageSource {
          Image = Image.FromFile("path/to/image.png", "image/png"),
        },
        config: segmentImageConfig);

    // Do something with the generated mask
    var mask = segmentImageResponse.GeneratedMasks.First().Mask;
  }
}
```

### Generate Videos

Generated videos can be either be returned by the API as bytes or a GCS URI for
Gemini platform. For Gemini Developer API, only a Files URI can be returned.

For Gemini, generated videos can be downloaded to a local file as follows:

```csharp
await client.Files.DownloadToFileAsync(
    generatedVideo: operation.Response.GeneratedVideos.First(),
    outputPath: "video.mp4"
);
```

#### Generate Videos (From Text)

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateVideosFromText {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var source = new GenerateVideosSource {
      Prompt = "Man with a dog",
    };

    var config = new GenerateVideosConfig {
      NumberOfVideos = 1,
    };

    var operation = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source, config: config);

    while (operation.Done != true) {
      try {
        await Task.Delay(10000);
        operation = await client.Operations.GetAsync(operation, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }
    // Do something with the generated video
    var video = operation.Response.GeneratedVideos.First().Video;
  }
}
```

#### Generate Videos (From Image)

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateVideosFromText {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var source = new GenerateVideosSource {
      // Prompt is optional if Image is provided
      Prompt = "Man with a dog",
      Image = Image.FromFile("images/man.png"),
    };

    var config = new GenerateVideosConfig {
      NumberOfVideos = 1,
    };

    var operation = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source, config: config);

    while (operation.Done != true) {
      try {
        await Task.Delay(10000);
        operation = await client.Operations.GetAsync(operation, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }
    // Do something with the generated video
    var video = operation.Response.GeneratedVideos.First().Video;
  }
}
```

#### Generate Videos (Frame Interpolation)

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateVideosFrameInterpolation {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var source = new GenerateVideosSource {
      Prompt = "At the park",
      Image = Image.FromFile("images/man.jpg"),
    };
    var config = new GenerateVideosConfig {
      NumberOfVideos = 1,
      LastFrame = Image.FromFile("images/dog.jpg"),
    };
    var operation = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source, config: config);

    while (operation.Done != true) {
      try {
        await Task.Delay(10000);
        operation = await client.Operations.GetAsync(operation, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }

    // Do something with the generated video
    var video = operation.Response.GeneratedVideos.First().Video;
  }
}
```

#### Generate Videos (From Reference Images)

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateVideosReferenceImages{
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);

    var source = new GenerateVideosSource {
      Prompt = "Chirping birds in a colorful forest",
    };
    List<VideoGenerationReferenceImage> referenceImages = new List<VideoGenerationReferenceImage>();
    referenceImages.Add(new VideoGenerationReferenceImage {
      Image = Image.FromFile("images/man.jpg"),
      ReferenceType = VideoGenerationReferenceType.ASSET,
    });
    var config = new GenerateVideosConfig {
      NumberOfVideos = 1,
      ReferenceImages = referenceImages,
    };
    var operation = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source, config: config);

    while (operation.Done != true) {
      try {
        await Task.Delay(10000);
        operation = await client.Operations.GetAsync(operation, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }

    // Do something with the generated video
    var video = operation.Response.GeneratedVideos.First().Video;
  }
}
```

#### Generate Videos (From Video)

Gemini Developer API only accepts previously generated videos.
Gemini platform accepts a Video from GCS URI.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GenerateVideosFromVideo {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);

    var source1 = new GenerateVideosSource {
      Prompt = "Man with a dog",
    };
    var operation1 = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source1, config: new GenerateVideosConfig{
          NumberOfVideos = 1,
    });

    while (operation1.Done != true) {
      try {
        await Task.Delay(10000);
        operation1 = await client.Operations.GetAsync(operation1, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }

    var source2 = new GenerateVideosSource {
      Prompt = "Driving through a tunnel.",
      Video = operation1.Response.GeneratedVideos.First().Video,
    };
    var operation2 = await client.Models.GenerateVideosAsync(
        model: "veo-3.1-generate-001", source: source2, config: new GenerateVideosConfig{
          NumberOfVideos = 1,
    });

    while (operation2.Done != true) {
      try {
        await Task.Delay(10000);
        operation2 = await client.Operations.GetAsync(operation2, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }
    // Do something with the generated video
    var video = operation2.Response.GeneratedVideos.First().Video;
  }
}
```

### Edit Video
Editing a video is only available on Gemini platform.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class EditVideoOutpaint {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);

    var source = new GenerateVideosSource {
      Prompt = "A mountain landscape",
      Video = new Video {
        Uri = "gs://bucket/inputs/editing_demo.mp4",
        MimeType = "video/mp4",
      },
    };

    var config = new GenerateVideosConfig {
      OutputGcsUri = outputGcsUri,
      AspectRatio = "16:9",
      Mask = new VideoGenerationMask {
        Image = new Image {
          GcsUri = "gs://bucket/inputs/video_outpaint_mask.png",
          MimeType = "image/png",
        },
        MaskMode = VideoGenerationMaskMode.OUTPAINT,
      },
    };
    var operation = await client.Models.GenerateVideosAsync(
        model: "veo-2.0-generate-exp", source: source, config: config);

    while (operation.Done != true) {
      try {
        await Task.Delay(10000);
        operation = await client.Operations.GetAsync(operation, null);
      } catch (TaskCanceledException) {
        System.Console.WriteLine("Task was cancelled while waiting.");
        break;
      }
    }
    var video = operation.Response.GeneratedVideos.First().Video;
  }
}
```

### Count Tokens

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class CountTokensExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var response = await client.Models.CountTokensAsync(
      model: "gemini-3.8-flash",
      contents: "What is the capital of France?"
    );

    Console.Writeline(response.TotalTokens);
  }
}

```

### Compute Tokens

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class ComputeTokensExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var response = await client.Models.ComputeTokensAsync(
      model: "gemini-3.8-flash",
      contents: "What is the capital of France?"
    );

    Console.Writeline(response.TokensInfo);
  }
}

```

### Embed Content

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class EmbedContentExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var response = await client.Models.EmbedContentAsync(
      model: "text-embedding-004",
      contents: "What is the capital of France?"
    );

    Console.WriteLine(response.Embeddings[0].Values);

    // Multimodal embedding with Gemini platform
    var client = new Client(enterprise: true);
    var contents = new List<Content> {
        new Content {
            Parts = new List<Part> {
                new Part { Text = "Hello." },
                new Part {
                    FileData = new FileData {
                        MimeType = "image/png",
                        FileUri = "gs://cloud-samples-data/generative-ai/image/a-man-and-a-dog.png"
                    }
                }
            }
        }
    };
    var config = new EmbedContentConfig {
        OutputDimensionality = 10,
        Title = "test_title",
        TaskType = "RETRIEVAL_DOCUMENT",
    };
    var mmResponse = await client.Models.EmbedContentAsync(
        model: "gemini-embedding-2-exp-11-2025", contents: contents, config: config);
    Console.WriteLine(mmResponse.Embeddings);
  }
}
```

### Get Model

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class GetModelExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    // get a base model
    var baseModelResponse = await client.Models.GetAsync(
      model: "gemini-3.8-flash"
    );

    // get a tuned model
    var tunedModelResponse = await client.Models.GetAsync(
      model: "models/your-tuned-model"
    );
  }
}
```

### Update Model

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class UpdateModelExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    var response = await client.Models.UpdateAsync(
      model: "models/your-tuned-model",
      config: new UpdateModelConfig { Description = "updated model description" }
    );

    Console.WriteLine(response.Description);
  }
}
```

### Delete Model

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class DeleteModelExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    await client.Models.DeleteAsync(
      model: "models/your-tuned-model"
    );
  }
}
```

### List Models

The `ListAsync` method returns a `Pager` object that allows you to iterate through pages of models. If `QueryBase` is set to `true` (the default) in `ListModelsConfig`, it lists base models; otherwise, it lists tuned models.

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class ListModelsExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    // List base models with default settings
    Console.WriteLine("Base Models:");
    var pager = await client.Models.ListAsync();
    await foreach(var model in pager)
    {
        Console.WriteLine(model.Name);
    }

    // List tuned models with a page size of 10
    Console.WriteLine("Tuned Models:");
    var config = new ListModelsConfig { QueryBase = false, PageSize = 10 };
    var tunedModelsPager = await client.Models.ListAsync(config);
    await foreach(var model in tunedModelsPager)
    {
        Console.WriteLine(model.Name);
    }
  }
}
```

## Batches
The `client.Batches` module can be used to manage batch jobs.
See `Create a client` section above to initialize a client.

### Create Batch Job
Batch jobs can be created from GCS URIs or BigQuery URIs when using Gemini
platform, or from Files or Inlined Requests when using the
Gemini API.

#### With GCS URI (Gemini platform only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateBatchWithGcs {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini platform in environment variables as instructed above.
        var client = new Client();
        var src = new BatchJobSource
        {
            GcsUri = new List<string> { "gs://unified-genai-tests/batches/input/generate_content_requests.jsonl" },
            Format = "jsonl"
        };
        var config = new CreateBatchJobConfig
        {
            DisplayName = "test_batch_gcs",
            Dest = new BatchJobDestination
            {
                GcsUri = "gs://unified-genai-tests/batches/output",
                Format = "jsonl"
            }
        };
        var response = await client.Batches.CreateAsync("gemini-3.8-flash", src, config);
        Console.WriteLine($"Created Gemini platform batch job: {response.Name}");
    }
}
```

#### With BigQuery URI (Gemini platform only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateBatchWithBigQuery {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini Enterprise Agent Platfrom in environment variables as instructed above.
        var client = new Client();
        var src = new BatchJobSource
        {
            BigqueryUri = "bq://storage-samples.generative_ai.batch_requests_for_multimodal_input",
            Format = "bigquery"
        };
        var config = new CreateBatchJobConfig
        {
            DisplayName = "test_batch_bigquery",
            Dest = new BatchJobDestination
            {
                BigqueryUri = "bq://REDACTED.unified_genai_tests_batches.generate_content_output",
                Format = "bigquery"
            }
        };
        var response = await client.Batches.CreateAsync("gemini-3.8-flash", src, config);
        Console.WriteLine($"Created Gemini platform batch job: {response.Name}");
    }
}
```

#### With Inlined Requests (Gemini API only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateBatchWithInlinedRequests {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini API in environment variables as instructed above.
        var client = new Client();
        var safetySettings = new List<SafetySetting>
        {
            new SafetySetting { Category = HarmCategory.HARM_CATEGORY_HATE_SPEECH, Threshold = HarmBlockThreshold.BLOCK_ONLY_HIGH }
        };
        var inlineRequest = new InlinedRequest
        {
            Contents = new List<Content>
            {
                new Content
                {
                    Parts = new List<Part> { new Part { Text = "Hello!" } },
                    Role = "user"
                }
            },
            Metadata = new Dictionary<string, string> { { "key", "request-1" } },
            Config = new GenerateContentConfig
            {
                SafetySettings = safetySettings
            }
        };
        var src = new BatchJobSource
        {
            InlinedRequests = new List<InlinedRequest> { inlineRequest }
        };
        var config = new CreateBatchJobConfig
        {
            DisplayName = "test_batch_inlined"
        };
        var response = await client.Batches.CreateAsync("gemini-3.8-flash", src, config);
        Console.WriteLine($"Created Gemini API batch job: {response.Name}");
    }
}
```

#### With File Name (Gemini API only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateBatchWithFile {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini API in environment variables as instructed above.
        var client = new Client();
        var src = new BatchJobSource
        {
            FileName = "files/your-file-id"
        };
        var config = new CreateBatchJobConfig
        {
            DisplayName = "test_batch_file"
        };
        var response = await client.Batches.CreateAsync("gemini-3.8-flash", src, config);
        Console.WriteLine($"Created Gemini API batch job: {response.Name}");
    }
}
```

### Create Embedding Batch Job
Embedding batch jobs are only supported in Gemini API, from Files or Inlined Requests.

#### With Inlined Requests (Gemini API only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateEmbeddingBatchWithInlinedRequests {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini API in environment variables as instructed above.
        var client = new Client();
        var src = new EmbeddingsBatchJobSource
        {
            InlinedRequests = new EmbedContentBatch
            {
                Config = new EmbedContentConfig { OutputDimensionality = 64 },
                Contents = new List<Content>
                {
                    new Content { Parts = new List<Part> { new Part { Text = "1" } } },
                    new Content { Parts = new List<Part> { new Part { Text = "2" } } },
                    new Content { Parts = new List<Part> { new Part { Text = "3" } } },
                }
            }
        };
        var config = new CreateEmbeddingsBatchJobConfig
        {
            DisplayName = "test_batch_embedding_inlined"
        };
        var response = await client.Batches.CreateEmbeddingsAsync("gemini-embedding-001", src, config);
        Console.WriteLine($"Created Gemini API embedding batch job: {response.Name}");
    }
}
```

#### With File Name (Gemini API only)
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateEmbeddingBatchWithFile {
    public static async Task main()
    {
        // assuming credentials are set up for Gemini API in environment variables as instructed above.
        var client = new Client();
        var src = new EmbeddingsBatchJobSource
        {
            FileName = "files/your-file-id",
        };
        var config = new CreateEmbeddingsBatchJobConfig
        {
            DisplayName = "test_batch_embedding_file"
        };
        var response = await client.Batches.CreateEmbeddingsAsync("gemini-embedding-001", src, config);
        Console.WriteLine($"Created Gemini API embedding batch job: {response.Name}");
    }
}
```

### Get Batch Job
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GetBatchJob {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        // Use a batch job name from a previously created batch job.
        var batchJob = await client.Batches.GetAsync(name: "batches/your-batch-job-name");
        Console.WriteLine($"Batch job name: {batchJob.Name}, State: {batchJob.State}");
    }
}
```

### Cancel Batch Job
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CancelBatchJob {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        // Use a batch job name from a previously created batch job.
        await client.Batches.CancelAsync(name: "batches/your-batch-job-name");
        Console.WriteLine("Batch job cancelled.");
    }
}
```

### List Batch Jobs
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class ListBatchJobs {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        var pager = await client.Batches.ListAsync(new ListBatchJobsConfig { PageSize = 10 });

        await foreach(var job in pager)
        {
            Console.WriteLine($"Batch job name: {job.Name}, State: {job.State}");
        }
    }
}
```

### Delete Batch Job
```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class DeleteBatchJob {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        // Use a batch job name from a previously created batch job.
        await client.Batches.DeleteAsync(name: "batches/your-batch-job-name");
        Console.WriteLine("Batch job deleted.");
    }
}
```

## Caches
The `client.Caches` module can be used to manage cached content.
See `Create a client` section above to initialize a client.

### Create Cache
Cacheable content can be created from Google Cloud Storage URIs when using
Gemini platform, or from File URIs when using the Gemini API.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateCache {
    public static async Task main()
    {
        // Example for Gemini platform with GCS URIs:
        var enterpriseClient = new Client(project: project, location: location, enterprise: true);
        var agenterpriseConfig = new CreateCachedContentConfig {
            Contents = new List<Content> {
                new Content {
                    Role = "user",
                    Parts = new List<Part> {
                        new Part { FileData = new FileData { FileUri = "gs://cloud-samples-data/generative-ai/pdf/2312.11805v3.pdf", MimeType = "application/pdf" } },
                        new Part { FileData = new FileData { FileUri = "gs://cloud-samples-data/generative-ai/pdf/2403.05530.pdf", MimeType = "application/pdf" } }
                    }
                }
            },
            DisplayName = "my-enterprise-cache",
            Ttl = "600s"
        };
        var enterpriseResponse = await agenterpriseClient.Caches.CreateAsync(model: "gemini-3.8-flash", config: enterpriseConfig);
        Console.WriteLine($"Created Gemini platform cache: {enterpriseResponse.Name}");

        // Example for Gemini API with File URIs:
        var geminiClient = new Client(apiKey: apiKey);
        var geminiConfig = new CreateCachedContentConfig {
            Contents = new List<Content> {
                new Content {
                    Role = "user",
                    Parts = new List<Part> {
                        new Part { FileData = new FileData { FileUri = "https://generativelanguage.googleapis.com/v1beta/files/file-id", MimeType = "application/pdf" } }
                    }
                }
            },
            DisplayName = "my-gemini-cache",
            Ttl = "600s"
        };
        var geminiResponse = await geminiClient.Caches.CreateAsync(model: "gemini-3.8-flash", config: geminiConfig);
        Console.WriteLine($"Created Gemini API cache: {geminiResponse.Name}");
    }
}
```

### Get Cache
```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class GetCache {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        // Use a cache name from a previously created cache.
        var cachedContent = await client.Caches.GetAsync(name: "cachedContents/your-cache-name", config: null);
        Console.WriteLine($"Cache name: {cachedContent.Name}, DisplayName: {cachedContent.DisplayName}");
    }
}
```

### Update Cache
```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class UpdateCache {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        var updateConfig = new UpdateCachedContentConfig { Ttl = "1200s" };
        // Use a cache name from a previously created cache.
        var cachedContent = await client.Caches.UpdateAsync(name: "cachedContents/your-cache-name", config: updateConfig);
        Console.WriteLine($"Cache updated. New expiration time: {cachedContent.ExpireTime}");
    }
}
```

### Delete Cache
```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class DeleteCache {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        // Use a cache name from a previously created cache.
        await client.Caches.DeleteAsync(name: "cachedContents/your-cache-name", config: null);
        Console.WriteLine("Cache deleted.");
    }
}
```

### List Caches
```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class ListCaches {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        var pager = await client.Caches.ListAsync(new ListCachedContentConfig { PageSize = 10 });

        await foreach(var cache in pager)
        {
            Console.WriteLine($"Cache name: {cache.Name}, DisplayName: {cache.DisplayName}");
        }
    }
}
```

## Tunings
The `client.Tunings` module exposes model tuning. See `Create a client`
section above to initialize a client.

### Create Tuning Job (Gemini platform only)

#### With simple training data

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateTuningJobSimple {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var trainingDataset = new TuningDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-2_0/text/sft_train_data.jsonl"
    };
    var tuningJob = await client.Tunings.TuneAsync(
      baseModel: "gemini-3.8-flash",
      trainingDataset: trainingDataset,
    );
    Console.WriteLine(tuningJob.State);
  }
}
```

#### Hyperparameters and Other Configs

The tuning job can be configured by several optional settings
available in Tune's config parameter. For example, we can configure
the number of epochs to train for, or specify a validation dataset.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CreateTuningJobWithConfig {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var trainingDataset = new TuningDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-2_0/text/sft_train_data.jsonl"
    };
    var validationDataset = new TuningValidationDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-2_0/text/sft_validation_data.jsonl"
    };
    var config = new CreateTuningJobConfig {
      TunedModelDisplayName = "Tuned Model",
      EpochCount = 3,
      LearningRateMultiplier = 0.5,
      ValidationDataset = validationDataset,
    };
    var tuningJob = await client.Tunings.TuneAsync(
      baseModel: "gemini-3.8-flash",
      trainingDataset: trainingDataset,
      config: config,
    );
    Console.WriteLine(tuningJob.State);
  }
}
```

#### Preference Tuning

You can perform preference tuning by setting `Method` to `TuningMethod.PREFERENCE_TUNING` in `CreateTuningJobConfig`.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class PreferenceTuningJob {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var trainingDataset = new TuningDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-1_5/text/sft_train_data.jsonl"
    };
    var config = new CreateTuningJobConfig {
      TunedModelDisplayName = "Tuned Model",
      Method = TuningMethod.PREFERENCE_TUNING,
      EpochCount = 1,
    };
    var tuningJob = await client.Tunings.TuneAsync(
      baseModel: "gemini-3.8-flash",
      trainingDataset: trainingDataset,
      config: config,
    );
    Console.WriteLine(tuningJob.State);
  }
}
```

#### Continuous Tuning

You can perform continuous tuning on a previously tuned model by passing
the tuned model's resource name as the `baseModel` parameter.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class ContinuousTuningJob {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);
    var trainingDataset = new TuningDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-2_0/text/sft_train_data.jsonl"
    };
    // Continuously tune a previously tuned model by passing in its resource name.
    var tunedModelResourceName = "models/your-tuned-model";
    var tuningJob = await client.Tunings.TuneAsync(
      baseModel: tunedModelResourceName,
      trainingDataset: trainingDataset,
    );
    Console.WriteLine(tuningJob.State);
  }
}
```

#### Distillation

You can perform distillation by setting `Method` to `TuningMethod.DISTILLATION` in `CreateTuningJobConfig`.

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class DistillationJob {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: true);

    // Prompt dataset
    var trainingDataset = new TuningDataset {
      GcsUri = "gs://cloud-samples-data/ai-platform/generative_ai/gemini-2_0/text/sft_train_data.jsonl"
    };

    var config = new CreateTuningJobConfig {
      Method = TuningMethod.DISTILLATION,
      BaseTeacherModel = "teacher-model-id",
      EpochCount = 1,
    };
    var tuningJob = await client.Tunings.TuneAsync(
      baseModel: "student-model-id",
      trainingDataset: trainingDataset,
      config: config,
    );
    Console.WriteLine(tuningJob.State);
  }
}
```

### Cancel Tuning Job

```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class CancelTuningJobExample {
  public static async Task main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client();

    // The tuning job resource name to cancel, retrieved from a created tuning job.
    var tuningJobResourceName = "tuningJobs/your-tuning-job";
    await client.Tunings.CancelAsync(tuningJobResourceName);
  }
}
```

### List Tuning Jobs
```csharp
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;

public class ListTuningJobs {
    public static async Task main()
    {
        // assuming credentials are set up in environment variables as instructed above.
        var client = new Client();
        var pager = await client.Tunings.ListAsync(new ListTuningJobsConfig { PageSize = 2 });

        await foreach(var tuningJob in pager)
        {
            Console.WriteLine($"Tuning job name: {tuningJob.Name}, State: {tuningJob.State}");
        }
    }
}
```

## Files (Gemini API only)

The Files feature are only supported for the Gemini API.

### Upload File

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class Files {
  public static async Task Main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: false);

    // uploading from local file path
    var uploadResponse1 = await client.Files.UploadAsync(filtePath: "path/to/your/file.png");
    Console.WriteLine($"Gemini API Files Upload Response: {uploadResponse1}");

    // uploading from bytes
    // using this fileBytes variable for demo purpose only
    byte[] fileBytes = await System.IO.File.ReadAllBytesAsync("path/to/your/file.png");
    var uploadResponse2 = await geminiClient.Files.UploadAsync(
          bytes: fileBytes,
          fileName: "file.png"
      );
      Console.WriteLine($"Gemini API Files Upload Response: {uploadResponse2}");
  }
}
```

### Get File

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class Files {
  public static async Task Main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: false);

    // usually, pattern is similar to this example "files/s0pa54alni6w"
    string fileName = "files/randomID";
    var getResponse = await client.Files.GetAsync(name: fileName);
    Console.WriteLine($"Gemini API Files Get Response: {getResponse}");

  }
}
```

### Delete File

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class Files {
  public static async Task Main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: false);

    // usually, pattern is similar to this example "files/s0pa54alni6w"
    string fileName = "files/randomID";
    var deleteResponse = await client.Files.DeleteAsync(name: fileName);
    Console.WriteLine($"Gemini API Files Delete Response: {deleteResponse}");

  }
}
```

### List File

```csharp
using Google.GenAI;
using Google.GenAI.Types;

public class Files {
  public static async Task Main() {
    // assuming credentials are set up in environment variables as instructed above.
    var client = new Client(enterprise: false);

    var pager = await client.Files.ListAsync();
    await foreach(var page in pager) {
      Console.WriteLine($"Gemini API Files List Response page: {page}");
    }

  }
}
```
