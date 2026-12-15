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
using System.Net.Http;
using System.Reflection;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests {
  // Kept separate from HttpApiClientTest to isolate Interactions HTTP client tests.
  [TestClass]
  public class InteractionsTimeoutTests {
    [TestMethod]
    public void InteractionsHttpClient_DefaultTimeout_IsNoTimeout() {
      var infinite = System.Threading.Timeout.InfiniteTimeSpan;

      var interactionsClient = new Google.GenAI.Interactions.Utils.GenAIHttpClient();
      var interactionsHttpClientField = typeof(Google.GenAI.Interactions.Utils.GenAIHttpClient).GetField(
          "httpClient", BindingFlags.NonPublic | BindingFlags.Instance);
      Assert.IsNotNull(interactionsHttpClientField);
      var interactionsHttpClient = (HttpClient)interactionsHttpClientField!.GetValue(interactionsClient)!;
      Assert.AreEqual(infinite, interactionsHttpClient.Timeout);
    }
  }
}
