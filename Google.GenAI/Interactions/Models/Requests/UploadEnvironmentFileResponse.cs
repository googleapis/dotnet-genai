// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#nullable enable
namespace Google.GenAI.Interactions.Models.Requests
{
    using Google.GenAI.Interactions.Models.Components;

    /// <summary>
    /// Response object returned after uploading a file to an environment workspace.
    /// </summary>
    public class UploadEnvironmentFileResponse
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public HTTPMetadata HttpMeta { get; set; } = new();

        /// <summary>
        /// Metadata of the uploaded file(s).
        /// </summary>
        public Google.GenAI.Interactions.Models.Environments.GetEnvironmentFilesResponse? Files { get; set; }
    }
}
