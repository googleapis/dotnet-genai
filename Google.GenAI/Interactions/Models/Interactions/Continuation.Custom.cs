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
namespace Google.GenAI.Interactions.Models.Interactions
{
    public partial class CreateModelInteraction
    {
        internal CreateModelInteraction ShallowClone() => (CreateModelInteraction)MemberwiseClone();
    }

    public partial class CreateAgentInteraction
    {
        internal CreateAgentInteraction ShallowClone() => (CreateAgentInteraction)MemberwiseClone();
    }

    public partial class Interaction
    {
        internal Interaction ShallowClone() => (Interaction)MemberwiseClone();
    }

    public partial class Usage
    {
        internal Usage ShallowClone() => (Usage)MemberwiseClone();
    }

    public partial class ModalityTokens
    {
        internal ModalityTokens ShallowClone() => (ModalityTokens)MemberwiseClone();
    }

    public partial class GroundingToolCount
    {
        internal GroundingToolCount ShallowClone() => (GroundingToolCount)MemberwiseClone();
    }
}
