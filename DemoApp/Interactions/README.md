# Interactions API .NET Demos

Runnable .NET 8 console examples for the `Google.GenAI.Interactions` API.

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- **Gemini Developer API (default):** set `GEMINI_API_KEY` (or `GOOGLE_API_KEY`).
- **Vertex AI:** set `GOOGLE_CLOUD_PROJECT` and `GOOGLE_CLOUD_LOCATION` (e.g. `global`), authenticate with Application Default Credentials (`gcloud auth application-default login`), and pass `--vertex` (or set `GOOGLE_GENAI_USE_ENTERPRISE=true` / `GOOGLE_GENAI_USE_VERTEXAI=true`).

Model and agent IDs are centralized in [`../Constants.cs`](../Constants.cs) (linked automatically into each demo via [`../Directory.Build.props`](../Directory.Build.props)). If you copy a `Program.cs` into your own project, replace `Constants.*` with literal model IDs (e.g. `"gemini-3.5-flash"`).

## Running Examples

Run a single example:

```bash
cd InteractionCreate
dotnet run
# Or on Vertex AI:
dotnet run -- --vertex
```

Run or build all Interactions examples from `DemoApp/`:

```bash
./run_all.sh          # Run against Gemini Developer API
./run_all.sh --vertex # Run against Vertex AI
./run_all.sh build    # Build only
```

## Examples

- **Core:** `InteractionCreate`, `InteractionCreateStreaming`, `InteractionGet`, `InteractionWithConfig`, `InteractionStructuredOutputJson`
- **State management:** `InteractionStateful`, `InteractionStateless`
- **Multimodal:** `InteractionMultimodalInputTextAndImage`, `InteractionMultimodalInputTextAndAudio`, `InteractionMultimodalResponseImage` *(Gemini Developer API)*, `InteractionMultimodalResponseAudio` *(Gemini Developer API)*
- **Tools & Function Calling:** `InteractionToolCallWithFunctions`, `InteractionFunctionCallingServerState`, `InteractionFunctionCallingClientState`, `InteractionToolCallWithCodeExecution`, `InteractionToolCallWithGoogleSearch`, `InteractionToolCallWithUrlContext`, `InteractionToolCallWithComputerUse`
- **Agents:** `InteractionDeepResearch`
