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
  /// Fine-tuning job creation request - optional fields.
  /// </summary>

  public record CreateTuningJobConfig {
    /// <summary>
    /// Used to override HTTP request options.
    /// </summary>
    [JsonPropertyName("httpOptions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HttpOptions ? HttpOptions { get; set; }

    /// <summary>
    /// The method to use for tuning (SUPERVISED_FINE_TUNING or PREFERENCE_TUNING or DISTILLATION or
    /// REINFORCEMENT_TUNING). If not set, the default method (SFT) will be used.
    /// </summary>
    [JsonPropertyName("method")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TuningMethod
        ? Method {
            get; set;
          }

    /// <summary>
    /// Validation dataset for tuning. The dataset must be formatted as a JSONL file.
    /// </summary>
    [JsonPropertyName("validationDataset")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TuningValidationDataset
        ? ValidationDataset {
            get; set;
          }

    /// <summary>
    /// The display name of the tuned Model. The name can be up to 128 characters long and can
    /// consist of any UTF-8 characters.
    /// </summary>
    [JsonPropertyName("tunedModelDisplayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? TunedModelDisplayName {
            get; set;
          }

    /// <summary>
    /// The description of the TuningJob
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? Description {
            get; set;
          }

    /// <summary>
    /// Number of complete passes the model makes over the entire training dataset during training.
    /// </summary>
    [JsonPropertyName("epochCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? EpochCount {
            get; set;
          }

    /// <summary>
    /// Multiplier for adjusting the default learning rate. 1P models only. Mutually exclusive with
    /// learning_rate.
    /// </summary>
    [JsonPropertyName("learningRateMultiplier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double
        ? LearningRateMultiplier {
            get; set;
          }

    /// <summary>
    /// If set to true, disable intermediate checkpoints and only the last checkpoint will be
    /// exported. Otherwise, enable intermediate checkpoints.
    /// </summary>
    [JsonPropertyName("exportLastCheckpointOnly")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool
        ? ExportLastCheckpointOnly {
            get; set;
          }

    /// <summary>
    /// The optional checkpoint id of the pre-tuned model to use for tuning, if applicable.
    /// </summary>
    [JsonPropertyName("preTunedModelCheckpointId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? PreTunedModelCheckpointId {
            get; set;
          }

    /// <summary>
    /// Adapter size for tuning.
    /// </summary>
    [JsonPropertyName("adapterSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AdapterSize
        ? AdapterSize {
            get; set;
          }

    /// <summary>
    /// Tuning mode for tuning.
    /// </summary>
    [JsonPropertyName("tuningMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TuningMode
        ? TuningMode {
            get; set;
          }

    /// <summary>
    /// Custom base model for tuning. This is only supported for OSS models in Gemini platform.
    /// </summary>
    [JsonPropertyName("customBaseModel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? CustomBaseModel {
            get; set;
          }

    /// <summary>
    /// The batch size hyperparameter for tuning. This is only supported for OSS models in Gemini
    /// platform.
    /// </summary>
    [JsonPropertyName("batchSize")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? BatchSize {
            get; set;
          }

    /// <summary>
    /// The learning rate for tuning. OSS models only. Mutually exclusive with
    /// learning_rate_multiplier.
    /// </summary>
    [JsonPropertyName("learningRate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double
        ? LearningRate {
            get; set;
          }

    /// <summary>
    /// Optional. The labels with user-defined metadata to organize TuningJob and generated
    /// resources such as Model and Endpoint. Label keys and values can be no longer than 64
    /// characters (Unicode codepoints), can only contain lowercase letters, numeric characters,
    /// underscores and dashes. International characters are allowed. See https://goo.gl/xmQnxf for
    /// more information and examples of labels.
    /// </summary>
    [JsonPropertyName("labels")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>
        ? Labels {
            get; set;
          }

    /// <summary>
    /// Weight for KL Divergence regularization, Preference Optimization tuning only.
    /// </summary>
    [JsonPropertyName("beta")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double
        ? Beta {
            get; set;
          }

    /// <summary>
    /// The base teacher model that is being distilled. Distillation only.
    /// </summary>
    [JsonPropertyName("baseTeacherModel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? BaseTeacherModel {
            get; set;
          }

    /// <summary>
    /// The resource name of the Tuned teacher model. Distillation only.
    /// </summary>
    [JsonPropertyName("tunedTeacherModelSource")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? TunedTeacherModelSource {
            get; set;
          }

    /// <summary>
    /// Multiplier for adjusting the weight of the SFT loss. Distillation only.
    /// </summary>
    [JsonPropertyName("sftLossWeightMultiplier")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double
        ? SftLossWeightMultiplier {
            get; set;
          }

    /// <summary>
    /// The Google Cloud Storage location where the tuning job outputs are written.
    /// </summary>
    [JsonPropertyName("outputUri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? OutputUri {
            get; set;
          }

    /// <summary>
    /// The encryption spec of the tuning job. Customer-managed encryption key options for a
    /// TuningJob. If this is set, then all resources created by the TuningJob will be encrypted
    /// with provided encryption key.
    /// </summary>
    [JsonPropertyName("encryptionSpec")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EncryptionSpec
        ? EncryptionSpec {
            get; set;
          }

    /// <summary>
    /// Reward function configuration for reinforcement tuning. Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("rewardConfig")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SingleReinforcementTuningRewardConfig
        ? RewardConfig {
            get; set;
          }

    /// <summary>
    /// Composite reward function configuration for reinforcement tuning. Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("compositeRewardConfig")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CompositeReinforcementTuningRewardConfig
        ? CompositeRewardConfig {
            get; set;
          }

    /// <summary>
    /// Number of different responses to generate per prompt during tuning. Reinforcement tuning
    /// only.
    /// </summary>
    [JsonPropertyName("samplesPerPrompt")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? SamplesPerPrompt {
            get; set;
          }

    /// <summary>
    /// How often at steps to evaluate the tuning job during training. Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("evaluateInterval")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? EvaluateInterval {
            get; set;
          }

    /// <summary>
    /// How often at steps to save checkpoints during training. Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("checkpointInterval")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? CheckpointInterval {
            get; set;
          }

    /// <summary>
    /// The maximum number of tokens to generate per prompt. Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("maxOutputTokens")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int
        ? MaxOutputTokens {
            get; set;
          }

    /// <summary>
    /// Indicates the maximum thinking depth. Use with earlier models shall result in error.
    /// Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("thinkingLevel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReinforcementTuningThinkingLevel
        ? ThinkingLevel {
            get; set;
          }

    /// <summary>
    /// Cloud Storage path to file containing validation dataset for tuning. The dataset must be
    /// formatted as a JSONL file. If no validation dataset is provided, by default the API splits
    /// 25% of the training dataset or 50 examples, whichever is larger, as the validation dataset.
    /// Reinforcement tuning only.
    /// </summary>
    [JsonPropertyName("validationDatasetUri")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string
        ? ValidationDatasetUri {
            get; set;
          }

    /// <summary>
    /// Deserializes a JSON string to a CreateTuningJobConfig object.
    /// </summary>
    /// <param name="jsonString">The JSON string to deserialize.</param>
    /// <param name="options">Optional JsonSerializerOptions.</param>
    /// <returns>The deserialized CreateTuningJobConfig object, or null if deserialization
    /// fails.</returns>
    public static CreateTuningJobConfig
        ? FromJson(string jsonString, JsonSerializerOptions? options = null) {
      try {
        return JsonSerializer.Deserialize(jsonString,
                                          JsonConfig.TypeInfo<CreateTuningJobConfig>(options));
      } catch (JsonException e) {
        Console.Error.WriteLine($"Error deserializing JSON: {e.ToString()}");
        return null;
      }
    }
  }
}
