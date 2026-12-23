# Changelog

## Version 2.8.0, released 2026-12-23


### New features

* add prompt_cache_key support to v1beta Interactions API ([2b1819b](https://github.com/googleapis/dotnet-genai/commit/2b1819bfbc7d68081e3a76002340822fb7688c0d))
* update discovery doc ([f355e0d](https://github.com/googleapis/dotnet-genai/commit/f355e0d49de6f63950f0846a50b41e498797c6ba))

## Version 2.7.0, released 2026-12-18


### New features

* **interactions:** update sdk model enum ([33fe882](https://github.com/googleapis/dotnet-genai/commit/33fe88210ee80eb06c03c5574bc963ce4c9f3a99))
* **interactions:** update sdk model enum ([ea1f6cd](https://github.com/googleapis/dotnet-genai/commit/ea1f6cde56a50e572ad078f5146e77ae39c09519))


### Documentation improvements

* lead the READMEs with the Interactions API ([ad9a8ac](https://github.com/googleapis/dotnet-genai/commit/ad9a8acbbf7b859c574efe8fb8b0b3f4838f2ee6))
* update discovery doc ([400cd5a](https://github.com/googleapis/dotnet-genai/commit/400cd5ab8dace0f0e21dc895a737e43f370f9e49))

## Version 2.6.0, released 2026-12-16


### New features

* Add Interactions API support (experimental) ([cc44fde](https://github.com/googleapis/dotnet-genai/commit/cc44fde437b32e396d336aac809ed60b72808ef0))
* add MediaProcessing.AUTO enum value for video processing ([5e2aba1](https://github.com/googleapis/dotnet-genai/commit/5e2aba1f65bf92d748602ef5ec25e310433670f7))
* expose "auto" video processing mode in Interactions API SDKs ([e530d0c](https://github.com/googleapis/dotnet-genai/commit/e530d0c220f12cd64071036a740a4a1c24f365a6))
* **interactions:** update sdk model enum ([8eb11dd](https://github.com/googleapis/dotnet-genai/commit/8eb11dd33d654b7278bad9ccd19e22a558828b75))
* sync Speakeasy OpenAPI generator to v2.973.0 and regenerate SDKs ([9dd31ea](https://github.com/googleapis/dotnet-genai/commit/9dd31ea0fd448e3dacec9ed3d155c61bd0a3209c))


### Bug fixes

* allow multiSpeakerVoiceConfig in Live API speechConfig ([ddb6dee](https://github.com/googleapis/dotnet-genai/commit/ddb6deecfd21b795ea08b8970c72cb323ad034f7))
* bump System.Text.Json from 10.0.8 to 10.0.16 ([ed2c88c](https://github.com/googleapis/dotnet-genai/commit/ed2c88c4de4cc6f70caabb200e8b48bcdf7b6d40))
* **interactions:** omit input-only cache_control from Interaction response models ([48577e3](https://github.com/googleapis/dotnet-genai/commit/48577e36aab601608ea044285fb86981936341a7))
* mark MimeTypes package reference as PrivateAssets="all" ([6357742](https://github.com/googleapis/dotnet-genai/commit/6357742dd8401b30a822637816000db1b33aafc0))
* Report the HTTP status when the Live API WebSocket handshake is rejected ([b2d460c](https://github.com/googleapis/dotnet-genai/commit/b2d460c267c108d5bca4fca8879ded1a167d7ea1))
* validate URL path parameters in template formatting, Files, and downloadMedia ([094719b](https://github.com/googleapis/dotnet-genai/commit/094719bdd1022db156a2a8c3316d102ebbf91be3))


### Documentation improvements

* Add .NET Interactions DemoApp examples ([8df29c2](https://github.com/googleapis/dotnet-genai/commit/8df29c233103f26e405373779a437cd1494e7c70))
* refresh discovery docstrings and Gemini platform support notes ([de5462d](https://github.com/googleapis/dotnet-genai/commit/de5462d5f063bb39f57f337d7d6ed464e03195e3))

## Version 2.5.0, released 2026-12-09


### New features

* expose cache_control on GenerateContentConfig ([a322c0b](https://github.com/googleapis/dotnet-genai/commit/a322c0b43e0988de7e1bea1af27b3c18ab0e6476))
* update discovery doc ([166b295](https://github.com/googleapis/dotnet-genai/commit/166b295598cc56ba037ed395245428c7ce5ca860))


### Documentation improvements

* update AutomaticActivityDetection.prefix_padding_ms docstring ([b5637ce](https://github.com/googleapis/dotnet-genai/commit/b5637cec97495678255faf458044818338215398))

## Version 2.4.0, released 2026-12-07


### New features

* Add `ImageConfig.background`, `ImageConfig.task` and `Part.image_metadata` ([daa95f7](https://github.com/googleapis/dotnet-genai/commit/daa95f7f8e637c182aa2f9beb1296292824c93aa))
* retry HTTP 529 by default; 529 is raised as a server error, and 429 is still retried (this feature will be ready after Jan 15 2027) ([203c143](https://github.com/googleapis/dotnet-genai/commit/203c1437e0a6d2eabd452df7e49910cbc8b08e02))
* support batch inputs and usage metadata for Gemini embedding models on Gemini Enterprise API ([9206ba3](https://github.com/googleapis/dotnet-genai/commit/9206ba341c9fc4247ab1b69cca8531449d4e61b9))


### Bug fixes

* expose service_tier on GenerateContentResponseUsageMetadata ([5c0549e](https://github.com/googleapis/dotnet-genai/commit/5c0549e9c8362ff503427d9e83202dccdad52281))
* preserve Candidate.finishMessage in Gemini Developer API responses ([03aff41](https://github.com/googleapis/dotnet-genai/commit/03aff41f5737f7797457794963351da5a4e7f11b))

## Version 2.3.0, released 2026-12-02


### New features

* Add `text_normalization` to `SpeechConfig` (Gemini API). ([f1d4bde](https://github.com/googleapis/dotnet-genai/commit/f1d4bde9cf850c01344b462a9bcb93790cc03c94))
* support server-side tool invocations on the Gemini platform ([4f68f4a](https://github.com/googleapis/dotnet-genai/commit/4f68f4a56a41e833bad6ea40b8f0577e78bbb48a))


### Documentation improvements

* note that the Live API and caches are not available on v1 ([b93953b](https://github.com/googleapis/dotnet-genai/commit/b93953b4e1582642cc0d819a64af758d1e7f7537))
* update the new brand name ([18dc81f](https://github.com/googleapis/dotnet-genai/commit/18dc81f8db5f8de7cec5ab4af65e2f8ef1f48230))

## Version 2.2.0, released 2026-11-16


### New features

* Add `XHIGH` and `xhigh` to `ThinkingLevel` across GenAI SDKs and CLI. ([0940673](https://github.com/googleapis/dotnet-genai/commit/094067347b919b745d867ca68c9e0de92fb73c2c))
* Add missing enum values to FinishReason and ReinforcementTuningThinkingLevel ([ad83e13](https://github.com/googleapis/dotnet-genai/commit/ad83e13e9a656ee970b171c7410e8e65a5613296))


### Bug fixes

* make Google.GenAI work in Native AOT apps ([57d9df3](https://github.com/googleapis/dotnet-genai/commit/57d9df38b97f6ec966f929d4b819333397029f73))


### Documentation improvements

* note that some models are not available on v1 ([2df8681](https://github.com/googleapis/dotnet-genai/commit/2df86819b86f5751d9b0dfe3e0130a78be0ec861))

## Version 2.1.0, released 2026-11-09


### New features

* Add `proactive_video` to `ProactivityConfig` for the Live API. ([b3f0f16](https://github.com/googleapis/dotnet-genai/commit/b3f0f163758376351a517eaeb1ad290716789438))
* add usage_metadata (including traffic_type) and truncated to EmbedContentResponse for Gemini Enterprise API ([52e1f54](https://github.com/googleapis/dotnet-genai/commit/52e1f541254a45f6f10d51318fd36214dd93c252))


### Documentation improvements

* update documentation links from ai.google.dev to aistudio.google.com. ([6501bf6](https://github.com/googleapis/dotnet-genai/commit/6501bf63cb640dab77039269aabdd8ab3296f778))

## Version 2.0.0, released 2026-11-06

### ⚠ BREAKING CHANGES

* **Default Gemini Developer API version is now `v1` (was `v1beta`)** ([010dbea](https://github.com/googleapis/dotnet-genai/commit/010dbea89671a70d3632efd5c9982be36e760dad))
  * Clients targeting the **Gemini Developer API** now default to API version `v1` instead of `v1beta`.
  * **No effect on Gemini Enterprise (Vertex AI) defaults:** Clients with `vertexAI: true` are **unaffected** by this default change and continue to default to `v1beta1`.
  * **Some models are not available on `v1`, notably:** the `gemini-flash-latest`, `gemini-flash-lite-latest` and `gemini-pro-latest` aliases, and some `-preview` models. They exist only on `v1beta`. To keep using them, use a specific stable model version, or switch back to `v1beta` as shown below.
  * **The Live API and context caching (`caches`) are not available on `v1`.** The Gemini Developer API serves them only on `v1beta`. To keep using them, switch back to `v1beta` as shown below.
  * **How to configure or restore the previous default via environment variable:** Set `GOOGLE_GENAI_API_VERSION` (works for both Gemini Developer API and Enterprise / Vertex AI clients when no version is set in code):
    ```bash
    # Restores the beta default ('v1beta' on Gemini Developer API, 'v1beta1' on Enterprise / Vertex AI)
    export GOOGLE_GENAI_API_VERSION=beta

    # Or set an explicit API version string on either platform (e.g. 'v1', 'v1beta', 'v1beta1')
    export GOOGLE_GENAI_API_VERSION=v1beta
    ```
  * **How to set the API version in code:** Pass `HttpOptions` when constructing `Client` (takes precedence over `GOOGLE_GENAI_API_VERSION`):
    ```csharp
    using Google.GenAI;
    using Google.GenAI.Types;

    var client = new Client(
        httpOptions: new HttpOptions { ApiVersion = "v1beta" }
    );
    ```

### New features

* Add `source_text` to `AudioTranscriptionConfig` and `SmartTranscriptionMode`. ([e1a2660](https://github.com/googleapis/dotnet-genai/commit/e1a26603a1cf96a7e9149b5a850bc112f997c053))
* Add MALFORMED_RESPONSE to FinishReason ([2afcef2](https://github.com/googleapis/dotnet-genai/commit/2afcef2dbd6d8371660b9c0d88b98645e4e7716f)), refs [#2937](https://github.com/googleapis/dotnet-genai/issues/2937)
* default Gemini API version to v1 instead of v1beta across SDKs ([010dbea](https://github.com/googleapis/dotnet-genai/commit/010dbea89671a70d3632efd5c9982be36e760dad))
* Disable GenerateVideos for Gemini API, update tests/READMEs ([e468b92](https://github.com/googleapis/dotnet-genai/commit/e468b927c7798696159f12f934da46b7fc44aa14))
* support GOOGLE_GENAI_API_VERSION environment variable across SDKs ([010dbea](https://github.com/googleapis/dotnet-genai/commit/010dbea89671a70d3632efd5c9982be36e760dad))
* update discovery doc ([d4b483a](https://github.com/googleapis/dotnet-genai/commit/d4b483a69f1caa26396e7eb6bb9870d82ccaa42b))


### Bug fixes

* **interactions:** align SDK User-Agent and x-goog-api-client headers ([a854c0f](https://github.com/googleapis/dotnet-genai/commit/a854c0f8a0bd43f7f9ce9738b32e099ad334d33c))
* respect configured and default API version for Gemini API file uploads across SDKs ([ae09e97](https://github.com/googleapis/dotnet-genai/commit/ae09e97eb72762ebe23b4f34d2b1ae2e7d41860b))

## Version 1.28.0, released 2026-10-28


### New features

* support video understanding in Gemini Developer API ([02081ea](https://github.com/googleapis/dotnet-genai/commit/02081ea110dc6f9fe1efa41c5317afa6ace3a49d))

## Version 1.27.0, released 2026-10-22


### New features

* Add `store` to `GenerateContentConfig` (Gemini Developer API only) and `labels` to `LiveConnectConfig`. ([36588f2](https://github.com/googleapis/dotnet-genai/commit/36588f2aa12cea7c19af4976c0537b0d4954cb3d))
* Add generation_output_config to GenerateContentConfig ([943c088](https://github.com/googleapis/dotnet-genai/commit/943c088c96247f53abc3f22f4e021e0b11fc6a5e))
* Add Live API in-session context updates (`send_context_update`) and types across GenAI SDKs. ([dcde8ab](https://github.com/googleapis/dotnet-genai/commit/dcde8ab01e38bbebd9282ad0f8ed3f36cf376409))
* update discovery doc ([5f7c93d](https://github.com/googleapis/dotnet-genai/commit/5f7c93d60aa475343dc3b36fe3035d99a183ff09))


### Bug fixes

* **genai:** raise mid-stream SSE errors and dropped connections consistently across SDKs; add continuation conformance tests ([312550c](https://github.com/googleapis/dotnet-genai/commit/312550cc46b908b997483052ea436225e86f04c5))

## Version 1.26.1, released 2026-10-14


### Bug fixes

* clear continuation state and preserve prompt feedback when continuation hop returns no candidates ([6b4a712](https://github.com/googleapis/dotnet-genai/commit/6b4a7123e15a92b0cb661a3648ab7032cb00bff3))
* fix the grounding metadata merging for automatic continuation in generate content and generate content stream ([24e77d2](https://github.com/googleapis/dotnet-genai/commit/24e77d2df49ab5f311fac5e0d1ece7e0bb3f620a))
* make continuation streams retry dropped hops, stop on prompt_feedback, and keep real errors in generate_content ([71b3539](https://github.com/googleapis/dotnet-genai/commit/71b3539b1671626027b0fece1a8c1987ac4b1845))

## Version 1.26.0, released 2026-10-13


### New features

* accumulate streaming continuation usage and expose InitialPromptTokenCount ([77bb16c](https://github.com/googleapis/dotnet-genai/commit/77bb16c45c477a222201e28f8f2e760c21883ef9))
* Add startOffset/endOffset to Transcription and interimTranscriptTimestampEnabled to RealtimeInputConfig ([57dc2b0](https://github.com/googleapis/dotnet-genai/commit/57dc2b045caab11596047ec8bafc42f5f74d3d8d))
* **cli:** update Speakeasy generator to v2.948.0, bump CLI to v0.4.2, and apply CLI overlay fixes ([1398a5c](https://github.com/googleapis/dotnet-genai/commit/1398a5c28864fbad946a63bbc07227b7b6a01c08))
* Support automatic continuation (long decoding) ([0f18069](https://github.com/googleapis/dotnet-genai/commit/0f18069b5f6713ac33c7cb1a04ce669f239d88be))


### Bug fixes

* clear intermediate CONTINUATION FinishReason in streaming continuation ([b5d5ee4](https://github.com/googleapis/dotnet-genai/commit/b5d5ee4e19c76d619458a1575c19667287c652e6))
* Raise default HTTP timeouts so long-running requests aren't killed client-side ([53e4ea1](https://github.com/googleapis/dotnet-genai/commit/53e4ea17687ab1fdf2e9c26771f9cdc093d0faf4))
* resume streaming generation from the latest checkpoint continuation token on mid-stream errors or cutoffs ([eefb99d](https://github.com/googleapis/dotnet-genai/commit/eefb99deea084aa999ba36d79de99bf52029aefb))

## Version 1.25.0, released 2026-10-07


### New features

* update discovery doc ([3facc36](https://github.com/googleapis/dotnet-genai/commit/3facc36efb5da2dbda7e1e57e6cae8bd23bc218e))


### Documentation improvements

* update generated SDK docstring examples to use gemini-flash-latest ([002b76b](https://github.com/googleapis/dotnet-genai/commit/002b76b5427b5a9c955863e2526bc63377dad3f5))

## Version 1.24.0, released 2026-10-01


### New features

* support continuation_token in GenerateContent ([8aeda26](https://github.com/googleapis/dotnet-genai/commit/8aeda26a35eb53fbd9fbe1b97ba512af4837ad3f))

## Version 1.23.0, released 2026-09-29


### New features

* add gcs_metrics_uri for exporting tuning job metrics. ([f50cea2](https://github.com/googleapis/dotnet-genai/commit/f50cea2e8a0454e8d8d360448b2ed5c06a91ee81))
* include labels for LiveClientSetup ([1714599](https://github.com/googleapis/dotnet-genai/commit/1714599d6553038c31cb6c251c854584672c2866))

## Version 1.22.0, released 2026-09-22


### New features

* **dotnet:** unify exception hierarchy ([9994576](https://github.com/googleapis/dotnet-genai/commit/99945768d08321457d4ee92ff3f16776478d9f25))
* expose SpeechMetadata, VoiceConfig.voice, and SpeechAnnotation in public GenAI SDKs ([49d72c2](https://github.com/googleapis/dotnet-genai/commit/49d72c22b1738af9b82437d979265bfc567e0315))
* pass RetryOptions (backoff timing + num attempts) to gaos ([b45b7a9](https://github.com/googleapis/dotnet-genai/commit/b45b7a921d05f7cff66847c0754e6220eb8b4247))
* support labels for Gemini API GenerateContent ([2c48284](https://github.com/googleapis/dotnet-genai/commit/2c4828406f8a95af43830839c559ff41a4952fa6))
* update discovery doc ([3078fc9](https://github.com/googleapis/dotnet-genai/commit/3078fc9e3558d27d4c91c57190686023449fef96))


### Documentation improvements

* update GenAI SDK README files to use gemini-flash-latest ([009ce28](https://github.com/googleapis/dotnet-genai/commit/009ce287d80fdc9b2c851bc1aab01e40eb17e2bb))

## Version 1.21.1, released 2026-09-11


### Bug fixes

* Supply options with a resolver that covers System.String in Transformers ([68fa69f](https://github.com/googleapis/dotnet-genai/commit/68fa69f10aa07f46e966fed6985cd57558a623d0)), refs [#421](https://github.com/googleapis/dotnet-genai/issues/421)

## Version 1.21.0, released 2026-08-31


### New features

* Add translation_config SDK support for GEAP. ([87555fd](https://github.com/googleapis/dotnet-genai/commit/87555fdde3fc63a934000f259f73eaf8c1021911))

## Version 1.20.0, released 2026-08-25


### New features

* Add AudioTranscriptionConfigMode ([cc087b0](https://github.com/googleapis/dotnet-genai/commit/cc087b0456bf4584a803c4ca36ba021bcf31cf1a))

## Version 1.19.0, released 2026-08-19


### New features

* Add `mode` enum (`VERBATIM`, `SMART`) to `AudioTranscriptionConfig` and `TranscriptionConfig`. ([ef959af](https://github.com/googleapis/dotnet-genai/commit/ef959af2c6a06e6893013ca4f67ad6a7f594e873))
* Add enable_data_retention to ToolParallelAiSearch, Add step_count to ReinforcementTuningHyperParameters, Add BidiGenerateContentSetup ([1b9d1d4](https://github.com/googleapis/dotnet-genai/commit/1b9d1d402e6bfd50017135924cae93caff5dc77f))
* Add IDLE state to live connection status enum and mark REQUIRES_ACTION as deprecated. ([2120ad1](https://github.com/googleapis/dotnet-genai/commit/2120ad1d9fbd7472753b4324568d4e0f1c6d1970))

## Version 1.18.0, released 2026-08-12


### New features

* add HTTP retry support via HttpOptions.RetryOptions ([1479fff](https://github.com/googleapis/dotnet-genai/commit/1479fffec906814ec07ce8dc26ca6a9b7e4a159f))
* Add interaction_status to LiveServerContent ([e621622](https://github.com/googleapis/dotnet-genai/commit/e6216222b547d546ce2aed9ec970ba5c21e6cca8))
* support API key with project/location in Vertex AI mode (Express Mode) ([f01e173](https://github.com/googleapis/dotnet-genai/commit/f01e173216442ac9a100f4be3712e314ce8058c7))

## Version 1.17.0, released 2026-08-06


### New features

* Add TOO_MANY_TOOL_CALLS to FinishReason enum. ([c5d5a53](https://github.com/googleapis/dotnet-genai/commit/c5d5a53d820c63d299bfae0f16b69001a1da98f7))
* Support GoogleMaps Tool grounding_types places and routing ([056b631](https://github.com/googleapis/dotnet-genai/commit/056b631a8d197714feebf11e7a5ebc65b677c12b))


### Bug fixes

* Add propertyOrdering auto-population for ResponseSchema and ResponseJsonSchema for Dotnet SDK ([e765485](https://github.com/googleapis/dotnet-genai/commit/e765485e13e58e07176744dfb0e4532e856310b8))

## Version 1.16.0, released 2026-07-28


### New features

* [GenerateContentConfig] Add GenerationConfig.audio_transcription_config and Part.audio_transcription. ([f7234c6](https://github.com/googleapis/dotnet-genai/commit/f7234c64ec35f0c2419d8a640be8f13fe8f38c46))
* Add flat `language_codes` field to `AudioTranscriptionConfig`. ([5e7e99e](https://github.com/googleapis/dotnet-genai/commit/5e7e99efe8bb0353f089ece50d380e55b29d91aa))

## Version 1.15.0, released 2026-07-21


### New features

* A new field `custom_vocabulary` is added to message `.google.cloud.aiplatform.v1beta1.BidiGenerateContentSetup` ([56ed30c](https://github.com/googleapis/dotnet-genai/commit/56ed30cadd25c15a06d228e689b45ab17806faa6))


### Bug fixes

* add deprecation warnings to Imagen generate_images, edit_images, generate_videos (if using prompt/text/image args), LiveConnectConfig.GenerationConfig which will be removed in the next major version ([97cd617](https://github.com/googleapis/dotnet-genai/commit/97cd6170ccd69f03ff480d18e3238957e969c460))
* Gracefully handle protected headers in Live.ConnectAsync ([b4d4050](https://github.com/googleapis/dotnet-genai/commit/b4d4050c6ef5a27972586334d783ae6531cf8d34)), closes [#377](https://github.com/googleapis/dotnet-genai/issues/377)

## Version 1.14.0, released 2026-07-15


### New features

* Add history config. ([c6e26d3](https://github.com/googleapis/dotnet-genai/commit/c6e26d3c205af0201cfe6564b92361b8270cd473))
* Pass in serializer options to be AOT compliant ([6020fe5](https://github.com/googleapis/dotnet-genai/commit/6020fe5575f1b75bfb3c9d031bc99fb90aa904b0))
* Populate per-modality prompt token count in embedding responses for gemini-embedding-2 ([ab46864](https://github.com/googleapis/dotnet-genai/commit/ab46864b384c831ea976271362a507b7bed4e5d5))

## Version 1.13.0, released 2026-07-08


### New features

* Add response_format and Translation_config in GenerationConfig ([de24c0d](https://github.com/googleapis/dotnet-genai/commit/de24c0d0447dc6b640721248892e8c318d2148b3))
* Add Tool.exa_ai_search for Gemini Enterprise API ([de24c0d](https://github.com/googleapis/dotnet-genai/commit/de24c0d0447dc6b640721248892e8c318d2148b3))
* Support GEMINI_API_KEY in dotnet. If both keys are supplied, use GOOGLE_API_KEY ([92fad5c](https://github.com/googleapis/dotnet-genai/commit/92fad5c9533288b635e8d9f83cfce9639503e646))
* voice consent signature types across all SDK languages. ([273a79d](https://github.com/googleapis/dotnet-genai/commit/273a79dcd97de3b5a85211ce22ebf46420c5753e))

## Version 1.12.0, released 2026-06-24


### New features

* Add ComputerUse.disabled_safety_policies ([e175c3e](https://github.com/googleapis/dotnet-genai/commit/e175c3e62f342141fa018877c123c68faf7e2c79))


### Documentation improvements

* fix typos across docstrings ([d617c05](https://github.com/googleapis/dotnet-genai/commit/d617c05d0f817d94ff9b98d38062ea28f25396e4))

## Version 1.11.0, released 2026-06-17


### New features

* Add audioOffset to VoiceActivity ([aedb860](https://github.com/googleapis/dotnet-genai/commit/aedb86021ccfd95a68e2b4f630679c8612b00673))
* Add interimInputTranscription to LiveServerContent ([aedb860](https://github.com/googleapis/dotnet-genai/commit/aedb86021ccfd95a68e2b4f630679c8612b00673))
* Add LanguageAuto, LanguageHints, and adaptationPhrases to AudioTranscriptionConfig ([aedb860](https://github.com/googleapis/dotnet-genai/commit/aedb86021ccfd95a68e2b4f630679c8612b00673))


### Bug fixes

* receive async surface error to user ([b6ef5cd](https://github.com/googleapis/dotnet-genai/commit/b6ef5cde7654466123315eed496d1bd4e948957d))


### Documentation improvements

* Clarify Live API START/END_SENSITIVITY_HIGH/LOW defaults are different in Gemini Live and Gemini Enterprise Agent Platform Live API ([943d826](https://github.com/googleapis/dotnet-genai/commit/943d826f2798e8116b09c35b9a2bc2c347440a23)), closes [#2555](https://github.com/googleapis/dotnet-genai/issues/2555)

## Version 1.10.0, released 2026-06-08


### New features

* Add Gemini Realtime provider implementing IRealtimeClient/IRealtimeClientSession ([2b92e85](https://github.com/googleapis/dotnet-genai/commit/2b92e8588548a3fa578d5206b77dbd3717ee6296))
* Add Gemini Realtime provider implementing IRealtimeClient/IRealtimeClientSession ([2b92e85](https://github.com/googleapis/dotnet-genai/commit/2b92e8588548a3fa578d5206b77dbd3717ee6296))
* Add ServiceTier to UsageMetadata ([421dc32](https://github.com/googleapis/dotnet-genai/commit/421dc3271c0ec5d0c408d556a4a50a0d34184cba))
* Add source-generated JSON serialization for AOT compatibility ([2b92e85](https://github.com/googleapis/dotnet-genai/commit/2b92e8588548a3fa578d5206b77dbd3717ee6296))
* Add Vertex AI convenience constructor to GoogleGenAIRealtimeClient ([2b92e85](https://github.com/googleapis/dotnet-genai/commit/2b92e8588548a3fa578d5206b77dbd3717ee6296))


### Documentation improvements

* Fix typo in Dotnet README ([1dca45e](https://github.com/googleapis/dotnet-genai/commit/1dca45e6317f57a33c12bdce8dfb5d2fc4758a2c))

## Version 1.9.0, released 2026-06-03


### New features

* Add Agent Platform MCP support to async generate_content ([cd69f04](https://github.com/googleapis/dotnet-genai/commit/cd69f04f56764c80121f9b5c8a89c21bd63dc694))
* Add transcription language code. ([a5bd3a9](https://github.com/googleapis/dotnet-genai/commit/a5bd3a965ee430e35ee3e71132f6c81ce859473d))
* Add TranslationConfig for live translation. ([7b99795](https://github.com/googleapis/dotnet-genai/commit/7b997958bd7993133b1cd47d084f8badb52073f4))
* Support ReinforcementTuning in GenAI SDK including ValidateReward API method. ([68e5560](https://github.com/googleapis/dotnet-genai/commit/68e55600761bda0162b3e0d52662ad99f37eda43))


### Bug fixes

* Propagate CancellationToken in GoogleGenAIChatClient.GetResponseAsync ([67a9f78](https://github.com/googleapis/dotnet-genai/commit/67a9f784518fb3679bfd0cc25582c6459438a1bb))
* Propagate CancellationToken in GoogleGenAIChatClient.GetResponseAsync ([67a9f78](https://github.com/googleapis/dotnet-genai/commit/67a9f784518fb3679bfd0cc25582c6459438a1bb))


### Documentation improvements

* A comment for field `enable_widget` in message `GoogleMaps` is changed ([89bd3db](https://github.com/googleapis/dotnet-genai/commit/89bd3db11ca5237daf8654ec83e85b2ba71f07e7))
* A comment for field `google_maps_widget_context_token` in message `GroundingMetadata` is changed ([89bd3db](https://github.com/googleapis/dotnet-genai/commit/89bd3db11ca5237daf8654ec83e85b2ba71f07e7))
* Fix ChatOptions setup in README.md ([2955411](https://github.com/googleapis/dotnet-genai/commit/295541159f2bde2581f112d3621843f4d7e19965))
* Fix ChatOptions setup in README.md ([2955411](https://github.com/googleapis/dotnet-genai/commit/295541159f2bde2581f112d3621843f4d7e19965))

## Version 1.8.0, released 2026-05-28


### New features

* additional computer_use field support for vertex. ([3c16fcd](https://github.com/googleapis/dotnet-genai/commit/3c16fcd26974efbe8cae3a492d480a320c9316f7))
* Support Reinforcement Tuning in GenAI SDK ([c74822e](https://github.com/googleapis/dotnet-genai/commit/c74822eef68cf0a3581fbb20ac5270bdc738f2d6))
* Update to Microsoft.Extensions.AI.Abstractions 10.6.0 ([81236bc](https://github.com/googleapis/dotnet-genai/commit/81236bc9f04d776dcb13a88d9ec3fca392edd557))
* Update to Microsoft.Extensions.AI.Abstractions 10.6.0 ([81236bc](https://github.com/googleapis/dotnet-genai/commit/81236bc9f04d776dcb13a88d9ec3fca392edd557))

## Version 1.7.0, released 2026-05-21


### New features

* add `enable_prompt_injection_detection` for Computer Use feature for the Gemini API. ([cfda72c](https://github.com/googleapis/dotnet-genai/commit/cfda72ceb4384257ca03bdb1c1f3d8cef5156d1b))


## Version 1.6.2, released 2026-05-14


### New features

* [Python] Multimodal file search ([73d24ad](https://github.com/googleapis/dotnet-genai/commit/73d24ad98dc6433cc6b2c6db6a2393d62d1b0ada))
* Add "eu" as a supported service location for Vertex AI platform. ([e1d2f36](https://github.com/googleapis/dotnet-genai/commit/e1d2f365a83c3c10c62e3d2a34302bc23ae9c7f9))
* Add `output_info` to `BatchJob` ([5f4ca93](https://github.com/googleapis/dotnet-genai/commit/5f4ca93044b916469846b389f4d5f413af76d62b))
* Add ImageResizeMode for GenerateVideos ([74083e6](https://github.com/googleapis/dotnet-genai/commit/74083e6aaa54277b8afcd0502675418a08dfcb0d))
* Add Live Avatar new fields ([fd82178](https://github.com/googleapis/dotnet-genai/commit/fd82178df207ad0afd51bd43e4d11f05f9a8b7c2))
* Add Vertex Dataset input and output options for batch jobs ([6b6c06c](https://github.com/googleapis/dotnet-genai/commit/6b6c06c04e72b8f4091abb03eb82b0313ee68cf3))
* Add webhook_config to batches.create() and models.generate_videos() ([a1e9528](https://github.com/googleapis/dotnet-genai/commit/a1e952882d186e3196502b90858a2d35ca298a36))
* Ephemeral token support for Live API ([4bd35cf](https://github.com/googleapis/dotnet-genai/commit/4bd35cfd39146041f6b24aa49941edd7fe9778a1))
* introduce enterprise appearance in dotnet genai sdk ([2ff5eb7](https://github.com/googleapis/dotnet-genai/commit/2ff5eb7fc3376ca424a9e86b614f1fca0c7189c8))
* support Blocking FunctionCall in Live API in AgentPlatform (Vertex) ([f72ca92](https://github.com/googleapis/dotnet-genai/commit/f72ca92832a3e3c1ddf16faa47a08774135b5765))
* support custom HttpClient factory ([d1fe71d](https://github.com/googleapis/dotnet-genai/commit/d1fe71dcd7b9fbe6d3c1391b5b8530f19f39a83c)), closes [#166](https://github.com/googleapis/dotnet-genai/issues/166)
* support speech to speech translation in Gemini Live ([e0e64a9](https://github.com/googleapis/dotnet-genai/commit/e0e64a9494d1739206ff75bffdf1cf51159cdde8))


### Bug fixes

* Streaming method doesn't handle multi-line SSE ([559dae3](https://github.com/googleapis/dotnet-genai/commit/559dae39eb45256fd60aeea509db9eb3621cc570))


### Miscellaneous chores

* release 1.6.2 ([8aa121f](https://github.com/googleapis/dotnet-genai/commit/8aa121f7c98a377c2e3640d0d789d23563c3619a))


### Documentation improvements

* replace Vertex AI with Gemini Enterprise Agent Platform ([c4ed542](https://github.com/googleapis/dotnet-genai/commit/c4ed542a75ede4dfa9c209c38e7004516e459df4))
* update doc string to replace `Vertex AI` with `Gemini Enterprise Agent Platform`, update method error message to replace `Vertex AI` with `Gemini Enterprise Agent Platform (previously known as Vertex AI)`, update converter error message to replace `Vertex AI` with `Gemini Enterprise Agent Platform` ([5eca351](https://github.com/googleapis/dotnet-genai/commit/5eca351032f576eb2616654b6dd441aeb78b5625))
* update Gemini Enterprise Agent Platform home page url ([d68c3a7](https://github.com/googleapis/dotnet-genai/commit/d68c3a72b12f62a7888045ffde6637ccd9949f73))

## Version 1.6.1, released 2026-03-31


### Bug fixes

* Fix handling of usage metadata in IChatClient ([e44705e](https://github.com/googleapis/dotnet-genai/commit/e44705e428af0d3278236b99c569a7d2a6843ff1))
* Fix service_tier enums. ([3df2f5f](https://github.com/googleapis/dotnet-genai/commit/3df2f5fcdf118f45f28e30b6ac5887fb2eaccef1))

## Version 1.6.0, released 2026-03-27


### New features

* Add labels field to Veo configs ([b089cb6](https://github.com/googleapis/dotnet-genai/commit/b089cb6356dfb32b267942f456f9c1441a5e8c32))
* Add model_status to GenerateContentResponse (Gemini API only) ([7b526d4](https://github.com/googleapis/dotnet-genai/commit/7b526d4db8d44975406a76c42a8b345563207338))
* Add part_metadata in Part (Gemini API only) ([7b526d4](https://github.com/googleapis/dotnet-genai/commit/7b526d4db8d44975406a76c42a8b345563207338))
* Add service tier to GenerateContent. ([4e8f820](https://github.com/googleapis/dotnet-genai/commit/4e8f820c784aa3c7ff1a661d624e25c4ba1164df))
* **genai:** add TURN_INCLUDES_AUDIO_ACTIVITY_AND_ALL_VIDEO to TurnCoverage ([594f64e](https://github.com/googleapis/dotnet-genai/commit/594f64e33065348b1dca3d99abe365b98f53df5c))
* support hyperparameters in distillation tuning ([e73defd](https://github.com/googleapis/dotnet-genai/commit/e73defd5fe495b4d0c0766d817915ce59069799f))
* Support rendered_parts in GroundingSupport ([7b526d4](https://github.com/googleapis/dotnet-genai/commit/7b526d4db8d44975406a76c42a8b345563207338))
* Update to Microsoft.Extensions.AI.Abstractions 10.4.0 ([dfcbbc4](https://github.com/googleapis/dotnet-genai/commit/dfcbbc414248e88ac8549822fa6f254c79db2700))
* Update to Microsoft.Extensions.AI.Abstractions 10.4.0 ([#247](https://github.com/googleapis/dotnet-genai/issues/247)) ([6ec6c07](https://github.com/googleapis/dotnet-genai/commit/6ec6c0732ed73eb1fe2508328904ca5327043ff8))


### Bug fixes

* reduce stringify json node in response ([2801e54](https://github.com/googleapis/dotnet-genai/commit/2801e54e4d3603e36f5b7e2f17acfb79e634b91d))
* remove redundant json stringify in converters ([a039bd8](https://github.com/googleapis/dotnet-genai/commit/a039bd8255a171022c066c34831f03f7df5431dd))
* support us region routing ([0d4ca46](https://github.com/googleapis/dotnet-genai/commit/0d4ca4683b66e71e0a51e3f85fa0b3a397304b52))

## Version 1.5.0, released 2026-03-18


### New features

* Support include_server_side_tool_invocations for genai. ([c304c12](https://github.com/googleapis/dotnet-genai/commit/c304c12289e1c0ce74e6f810481217900b742814))
* Update to Microsoft.Extensions.AI.Abstractions 10.4.0 ([#247](https://github.com/googleapis/dotnet-genai/issues/247)) ([b16b93f](https://github.com/googleapis/dotnet-genai/commit/b16b93f7f20409b552ff720cbfe412bef2e7e644))


### Bug fixes

* use deep copy in Common.cs to avoid large string operation that introduces OutOfMemeory exceptions ([501e586](https://github.com/googleapis/dotnet-genai/commit/501e5864904364000cfa910a56859047231477c5))

## Version 1.4.0, released 2026-03-12


### New features

* Add inference_generation_config to EvaluationConfig for Tuning ([9c46031](https://github.com/googleapis/dotnet-genai/commit/9c460311d71e70e23b5c29e691e9499d521b4257))
* Allow custom endpoints for authentication with Vertex AI in C# ([da18a06](https://github.com/googleapis/dotnet-genai/commit/da18a068076682354faf52c9098d6a778e70c74a))
* enable language code for audio transcription config in Live API for Vertex AI ([e723b0a](https://github.com/googleapis/dotnet-genai/commit/e723b0a61db33949057111b3e644d28f05c13eb6))
* Implement RegisterFiles ([aa946e4](https://github.com/googleapis/dotnet-genai/commit/aa946e43c783f9e97ad5c27fa5bde44a43225e63))


### Bug fixes

* Compilation for .NET SDK versions 8.0.300 and 8.0.301 ([2ec2fd5](https://github.com/googleapis/dotnet-genai/commit/2ec2fd5d56d2587ead922ac5ed3841df9684c461))

## Version 1.3.0, released 2026-03-02


### New features

* create Part.FromText, Part.FromUri, Part.FromBytes, Part.FromFunctionCall, Part.FromFunctionResponse, Part.FromExecutableCode, Part.FromCodeExecutionResult, quick accessors to facilitate fast Part record creation ([bc4203e](https://github.com/googleapis/dotnet-genai/commit/bc4203e206dadf33b1c7287f8dd12958768298b9))
* include response.Text, response.FunctionCalls, response.ExecutableCode, response.CodeExecutionResult response.Parts quick accessor to GenerateContentResponse record ([94b99d6](https://github.com/googleapis/dotnet-genai/commit/94b99d64a1ad4989b28086e7f78003cb4e737f50))
* Update data types from discovery doc. ([b9218ac](https://github.com/googleapis/dotnet-genai/commit/b9218ac8b1ac941969f984845845a954eeb1cd1e))


### Bug fixes

* Use response ID as message ID in chat client implementation ([df5231e](https://github.com/googleapis/dotnet-genai/commit/df5231e5a4c1c47d99f0aa4c045157040239ea88))

## Version 1.2.0, released 2026-02-25


### New features

* Add Image Grounding support to GoogleSearch tool ([2c81645](https://github.com/googleapis/dotnet-genai/commit/2c8164584b2a48da69ed88fd5a9b1b1bed45d801))
* enable server side MCP and disable all other AFC when server side MCP is configured. ([46ca4c1](https://github.com/googleapis/dotnet-genai/commit/46ca4c191b8623c81f38e2602954a2bbfc208b33))

## Version 1.1.0, released 2026-02-19


### New features

* Support multimodal embedding for Gemini Embedding 2.0 and support MaaS models in Models.embed_content() (Vertex AI API) ([0af5cf5](https://github.com/googleapis/dotnet-genai/commit/0af5cf527989fb4ae6bc782afae51fc7f7fc3ea8))
* Update to M.E.AI.Abstractions 10.3.0 and add reasoning support ([2d51687](https://github.com/googleapis/dotnet-genai/commit/2d516870b37eac6dbe576f44f4ddc8b028be1093))

## Version 1.0.0, released 2026-02-12


### ⚠ BREAKING CHANGES

* Refactor enums to use smart string struct representations for forward compatibility, change enum value names from UPPER_SNAKE_CASE to PascalCase to conform to Dotnet naming conventions

### New features

* enable cancellation token ([#86](https://github.com/googleapis/dotnet-genai/issues/86)) ([c409d99](https://github.com/googleapis/dotnet-genai/commit/c409d991c58c5aa47de9c57a6a86e3c00a3f4c46))
* Refactor enums to use smart string struct representations for forward compatibility, change enum value names from UPPER_SNAKE_CASE to PascalCase to conform to Dotnet naming conventions ([14fb35b](https://github.com/googleapis/dotnet-genai/commit/14fb35b43507273baca1fa9138be80b22dd2bcf1))
* Support encryption_spec in tuning job creation configuration for GenAI SDK ([c5ac0d2](https://github.com/googleapis/dotnet-genai/commit/c5ac0d2dfada6ebefabbf55038752350b04a4a31))


### Miscellaneous chores

* release 1.0.0 ([d6277aa](https://github.com/googleapis/dotnet-genai/commit/d6277aa3c864a6db8a972e2fc1b6e7d2060ae5f3))


### Documentation improvements

* Add docstrings to C# and Python SDK Operations methods. ([06e84cd](https://github.com/googleapis/dotnet-genai/commit/06e84cd6e56fa19b8c58a031a0d7fd34438183fa))
* fix typo in readme ([#179](https://github.com/googleapis/dotnet-genai/issues/179)) ([43f2c02](https://github.com/googleapis/dotnet-genai/commit/43f2c02bf3dafd3b8d918f31b8e70609debd67f4))
* update cancellation token docs ([008b666](https://github.com/googleapis/dotnet-genai/commit/008b666f36e30204b761ed817030c4257e3a82d7))

## Version 0.15.0, released 2026-02-04


### New features

* Update data types from discovery doc. ([e504eb8](https://github.com/googleapis/dotnet-genai/commit/e504eb8285657a71dffed9bb3abdbb4731fc6844))


### Documentation improvements

* Update Dotnet Test Server usage caveats for recording redaction in E2E test dev guide ([6f517b6](https://github.com/googleapis/dotnet-genai/commit/6f517b67c86500202c9e274e74f8acf944886df0))

## Version 0.14.0, released 2026-01-30


### New features

* Support distillation tuning ([1c6c012](https://github.com/googleapis/dotnet-genai/commit/1c6c012ac4e8fee31508edb95e62758ab017a826))
* Support OSS Tuning in GenAI SDK ([2e897ed](https://github.com/googleapis/dotnet-genai/commit/2e897ed6b02915b3f82deb781956cee59af53c5f))


### Bug fixes

* Add metadata in batch inlined response ([4d3e138](https://github.com/googleapis/dotnet-genai/commit/4d3e138ad21e6ce78586474594e3404b98e2f342))

## Version 0.13.1, released 2026-01-22


### Bug fixes

* use converter to parse LiverServerMessage ([2420c8b](https://github.com/googleapis/dotnet-genai/commit/2420c8b57f3b2f778679196d12008663deabaa3b))

## Version 0.13.0, released 2026-01-18


### New features

* Add ModelArmorConfig support for prompt and response sanitization via the Model Armor service ([8c8ab76](https://github.com/googleapis/dotnet-genai/commit/8c8ab768fd4723958728d276f4d1d08fe5eef055))
* Update data types from discovery doc. ([5e95a01](https://github.com/googleapis/dotnet-genai/commit/5e95a012247f1eab30936f6d6b29740675c762a8))
* Update data types from discovery doc. ([ee91b30](https://github.com/googleapis/dotnet-genai/commit/ee91b30a17c695203c15dcd9ad91c96b332d60f5))

## Version 0.12.0, released 2026-01-15


### New features

* voice activity support ([ca3ce95](https://github.com/googleapis/dotnet-genai/commit/ca3ce95e48f1fc6dff23110385dd124d887f0b47))

## Version 0.11.0, released 2026-01-14


### New features

* Add Microsoft.Extensions.AI implementations to Google.GenAI ([e39b1f5](https://github.com/googleapis/dotnet-genai/commit/e39b1f540ec1895ea35fb7a52dc30116a57090ba))

## Version 0.10.0, released 2026-01-07


### ⚠ BREAKING CHANGES

* replace netstandard2.1 target with netstandard2.0

### New features

* Add minimal and medium thinking levels. ([60ba497](https://github.com/googleapis/dotnet-genai/commit/60ba49781b9d75ed2a2de9e274cb68d16197f5e9))
* Add minimal and medium thinking levels. ([e8e5fb2](https://github.com/googleapis/dotnet-genai/commit/e8e5fb264873e9508dd890eaa3ca4057fee886a2))
* Add minimal and medium thinking levels. ([06f8a92](https://github.com/googleapis/dotnet-genai/commit/06f8a9242034c08dfe9fdc6e068c15a498423e19))
* Add PersonGeneration to ImageConfig for Vertex Gempix ([d147baa](https://github.com/googleapis/dotnet-genai/commit/d147baa9f4aaa6ed7687c2c2b3c2099d68f834fe))
* Add Support for .Net Standard 2.0 ([35248b5](https://github.com/googleapis/dotnet-genai/commit/35248b52ac4a0c669cfc6a183b7d42454ccecbf0))
* Add Support for .Net Standard 2.0 ([35248b5](https://github.com/googleapis/dotnet-genai/commit/35248b52ac4a0c669cfc6a183b7d42454ccecbf0))
* Add Support for .Net Standard 2.0 ([#90](https://github.com/googleapis/dotnet-genai/issues/90)) ([aa628a0](https://github.com/googleapis/dotnet-genai/commit/aa628a0fa2e093dc600deed16c55bd728516b839))
* Add ultra high resolution to the media resolution in Parts. ([f9a971f](https://github.com/googleapis/dotnet-genai/commit/f9a971f8980264f5cfbc55b8b258aa6721f8e402))
* replace netstandard2.1 target with netstandard2.0 ([40da95d](https://github.com/googleapis/dotnet-genai/commit/40da95d5902c86a853ccca56d7343784b2f45d50))
* support multi speaker for Vertex AI ([8a81239](https://github.com/googleapis/dotnet-genai/commit/8a812397982f66d1d17555e59c1d94f3f6c5b018))


### Documentation improvements

* Update Virtual Try-On model id in samples and docstrings ([6dbbac8](https://github.com/googleapis/dotnet-genai/commit/6dbbac8437551ec333e71d7970356b4d0b935972))

## Version 0.9.0, released 2025-12-10


### New features

* Add enableEnhancedCivicAnswers feature in GenerateContentConfig ([f2e199d](https://github.com/googleapis/dotnet-genai/commit/f2e199d084fec74b68119dcfdc4542f193fd2a58))
* Add IMAGE_RECITATION and IMAGE_OTHER enum values to FinishReason ([7a825bd](https://github.com/googleapis/dotnet-genai/commit/7a825bd86a53f34cdcf74c2463900a3939ed8d77))
* Add voice activity detection signal. ([6ff3f01](https://github.com/googleapis/dotnet-genai/commit/6ff3f0137114b30e9a0c03067570c33ae05f805f))

## Version 0.8.0, released 2025-12-08


### New features

* Add DownloadAsync overloaded methods for Video and GeneratedVideo ([fb1cb85](https://github.com/googleapis/dotnet-genai/commit/fb1cb85dd0531f7f0c7aad00b578b6e3224e8cbe))
* Add DownloadToFileAsync overloaded methods for Video and GeneratedVideo ([3e57601](https://github.com/googleapis/dotnet-genai/commit/3e5760186ff06e2ae250b8cdda7ad238ed81d1f7))
* Support ReplicatedVoiceConfig ([66e7cd4](https://github.com/googleapis/dotnet-genai/commit/66e7cd4524a7a3927af649c6fb4e825380a47201))

## Version 0.7.0, released 2025-12-04


### New features

* Add Caches module to Dotnet SDK (create, get, delete, update, list) ([dce6173](https://github.com/googleapis/dotnet-genai/commit/dce61736426d404b28b678ac835174f8c686f717))
* Add generate_videos Video Generation and generic operations support in Dotnet SDK ([1a18f8c](https://github.com/googleapis/dotnet-genai/commit/1a18f8cacf2a16979e6838a80828b9f138f9d9b0))
* Add support for models.embed_content(), models.get(), models.update(), and models.delete() in C# SDK ([a3b8c21](https://github.com/googleapis/dotnet-genai/commit/a3b8c21a2bb54de8707e4919834a9ef40984f574))
* Add support for Tunings.tune() and Tunings.get() in Dotnet SDK ([39b7e6c](https://github.com/googleapis/dotnet-genai/commit/39b7e6c67f770d87bb70219c006e1e7ab078fbfc))
* create pager ([aa20330](https://github.com/googleapis/dotnet-genai/commit/aa20330772619423aafb2c55d8750b6bf4674c9a))
* Support Batches module for C# SDK (Create, CreateEmbeddings, Get, Cancel, List, Delete) ([3cb3486](https://github.com/googleapis/dotnet-genai/commit/3cb34867b117c3e1a17878cb99df9c81d8f4e7db))
* support compute tokens in Models module ([9ec457e](https://github.com/googleapis/dotnet-genai/commit/9ec457e61d833ccecad137f55bd38325c95d0f25))
* support count tokens feature in Models module ([b9b095c](https://github.com/googleapis/dotnet-genai/commit/b9b095cd11bf4bf33c8fb612288d34cf82021758))
* support Files List, Get, Upload, Download, Delete ([904b1aa](https://github.com/googleapis/dotnet-genai/commit/904b1aa7b33f694a2d9fda5fee93f36c0f3fa966))
* Support Models.ListAsync(), quota project authentication, and URL filter handling for list methods ([bec0233](https://github.com/googleapis/dotnet-genai/commit/bec0233baae5e00842af72b904fa459573159aeb))
* Support the cancel method in the C# SDK Tunings module ([26a0bb3](https://github.com/googleapis/dotnet-genai/commit/26a0bb379b1f43dea93002dad6422ea579ed8820))
* Support the list method in the Dotnet SDK Tunings module ([2072ba1](https://github.com/googleapis/dotnet-genai/commit/2072ba16730dd47726501b07afccc13049d75447))


### Bug fixes

* use timeout cancellation token for live close async ([b385da5](https://github.com/googleapis/dotnet-genai/commit/b385da5a0c86a583c49bbb51f3c6e2da57c06171))


### Documentation improvements

* Recommend using response_json_schema in error messages and docstrings. ([fd564bc](https://github.com/googleapis/dotnet-genai/commit/fd564bc963a24440317f40b75a096fb8829022a2))
* update count tokens example in README ([b333a7c](https://github.com/googleapis/dotnet-genai/commit/b333a7c7c54f0e3fdaf7338ae7f807b955e332b0))

## Version 0.6.0, released 2025-11-18


### New features

* add display name to FunctionResponseBlob ([4385bf9](https://github.com/googleapis/dotnet-genai/commit/4385bf9b170294ca6a8403f059ff080555277698))
* add display name to FunctionResponseFileData ([5ad6397](https://github.com/googleapis/dotnet-genai/commit/5ad6397746defd5a19a5c46c804c0fc7a8f2f59f))
* Add generate_content_config.thinking_level ([1773949](https://github.com/googleapis/dotnet-genai/commit/17739497e3c5ec480e540b665a0bf039d243bcf6))
* Add image output options to ImageConfig for Vertex ([06bee26](https://github.com/googleapis/dotnet-genai/commit/06bee2636da98d0fdfda539b23253317ec16d379))
* Add part.media_resolution ([1773949](https://github.com/googleapis/dotnet-genai/commit/17739497e3c5ec480e540b665a0bf039d243bcf6))
* support Function call argument streaming for all languages ([467fbe4](https://github.com/googleapis/dotnet-genai/commit/467fbe4a12e16866f5544d58582983e25ed1b1e1))

## Version 0.5.0, released 2025-11-12


### New features

* Add FileSearch tool and associated FileSearchStore management APIs ([b4734d7](https://github.com/googleapis/dotnet-genai/commit/b4734d70b8d243f78ed27e6c548036fec82d6ee9))
* Add image_size to ImageConfig (Early Access Program) ([587208c](https://github.com/googleapis/dotnet-genai/commit/587208caa6554ec2f5beb2862f69ed38c430346c))


### Bug fixes

* Fix base_steps parameter for recontext_image ([0f22c7e](https://github.com/googleapis/dotnet-genai/commit/0f22c7e6ce2f257faff75786496f25136b616ca6))

## Version 0.4.0, released 2025-11-05


### New features

* Add FileSearch tool and associated FileSearchStore management APIs ([9869797](https://github.com/googleapis/dotnet-genai/commit/98697979ae6120f6ede560da21c9e5c6c7105648))
* Add RecontextImage support in Dotnet SDK ([f314213](https://github.com/googleapis/dotnet-genai/commit/f314213803c69a68eb63984883a51373e6501a5b))
* Add safety_filter_level and person_generation for Imagen upscaling ([299c8d3](https://github.com/googleapis/dotnet-genai/commit/299c8d390fa2b41ac0e67af65186b723e2406f06))
* Added phish filtering feature. ([deaf715](https://github.com/googleapis/dotnet-genai/commit/deaf715682d73a126e681163ca2df5ab1480532a))
* Auto-detect MIME type in Image.FromFile in Dotnet SDK ([8d0b59e](https://github.com/googleapis/dotnet-genai/commit/8d0b59ea127a56c1f01bbb4d882e910744729f84))


### Documentation improvements

* Add docstring for enum classes that are not supported in Gemini or Vertex API ([91da8bf](https://github.com/googleapis/dotnet-genai/commit/91da8bf2f93fdc10f8e6c4a5129ac1fff3bf9bf5))

## Version 0.3.0, released 2025-10-24


### New features

* Add enable_enhanced_civic_answers in GenerationConfig ([5eff838](https://github.com/googleapis/dotnet-genai/commit/5eff838364d5d1c0b3f7bd523a451bd2f7e08e58))
* Add Imagen EditImage support in Dotnet SDK ([3055dca](https://github.com/googleapis/dotnet-genai/commit/3055dcaf5874c76e8b5c2987b499d59bebfbd9ba))
* Add labels field to Imagen configs ([20ecf3f](https://github.com/googleapis/dotnet-genai/commit/20ecf3f9595549378fe4c805cb4316405e93df52))
* Add SegmentImage support in Dotnet SDK ([2201d74](https://github.com/googleapis/dotnet-genai/commit/2201d74da2eff6acaa8fb619143ccc18d2b663f0))
* Enable Google Maps tool for Genai. ([794fba8](https://github.com/googleapis/dotnet-genai/commit/794fba8642d78f56e38a0e12cbf8eb8d30645dc1))
* Support enableWidget feature in GoogleMaps ([7d4ff93](https://github.com/googleapis/dotnet-genai/commit/7d4ff935bd7031ac4f3572ccaa3323e99679255b))
* support jailbreak in HarmCategory and BlockedReason ([11210cf](https://github.com/googleapis/dotnet-genai/commit/11210cf753f09c58260c506f7c0a84f6df02a310))
* support netstandard2.1 build (fix [#56](https://github.com/googleapis/dotnet-genai/issues/56)) ([6803eeb](https://github.com/googleapis/dotnet-genai/commit/6803eeb80bfdb3173b1b602c4f391c5b0d7d7d8d))


### Documentation improvements

* Add docstring for classes and fields that are not supported in Gemini or Vertex API ([d1be9eb](https://github.com/googleapis/dotnet-genai/commit/d1be9ebb67394eae7cc8db5f78e9e545e31053bf))
* update full API reference GitHub Page in README ([353b288](https://github.com/googleapis/dotnet-genai/commit/353b2884d117e2cb8d9a46eb82a84990ab90db97))
* update README to reflect the support of netstandard2.1 ([ffb5c42](https://github.com/googleapis/dotnet-genai/commit/ffb5c4240dda5a5711345dd4c18105642225d010))
* update readme to trigger release please ([a916ba0](https://github.com/googleapis/dotnet-genai/commit/a916ba0a3e7ca183666040b8d6681d59e7f4886f))

## Changelog

### Features

* Add support for `GenerateContentAsync`, `GenerateContentStreamAsync`, `GenerateImagesAsync`, and 3 Live APIs, which includes `SendClientContentAsync`, `SendRealtimeInputAsync` and `SendToolResponseAsync`.([c9fbf99](https://github.com/googleapis/dotnet-genai/commit/c9fbf99b6bac159260ed66938854c4e8c211e910))

* Add `FunctionResponsePart` & `ToolComputerUse.excludedPredefinedFunctions`. ([29210c6](https://github.com/googleapis/dotnet-genai/commit/29210c64cdc8ff534ddbe49ef7e3d1b1861f2902))

### Documentation

* Automatically generate API documentation and host it in GitHub Pages([5538043](https://github.com/googleapis/dotnet-genai/commit/5538043ea91a2fad1bb75d14e08414dfe3a2d6b5))
