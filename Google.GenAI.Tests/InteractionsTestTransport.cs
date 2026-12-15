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

using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ClientOptions = Google.GenAI.Types.ClientOptions;
using HttpOptions = Google.GenAI.Types.HttpOptions;
using HttpRetryOptions = Google.GenAI.Types.HttpRetryOptions;

namespace Google.GenAI.Tests;

internal sealed record RecordedRequest(HttpMethod Method, string Uri, string? ContentType, string? Body);

internal sealed class InteractionsTestTransport(params (HttpStatusCode Status, string Body)[] responses) : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new(responses);

    public List<RecordedRequest> Requests { get; } = new();

    public RecordedRequest Single => Requests.Single();

    public Client CreateClient() =>
        new Client(
            apiKey: "test-api-key",
            httpOptions: new HttpOptions
            {
                BaseUrl = "https://example.test",
                ApiVersion = "v1beta",
                RetryOptions = new HttpRetryOptions { Attempts = 1 },
            },
            clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(this) });

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(
            request.Method, request.RequestUri!.AbsoluteUri, request.Content?.Headers.ContentType?.MediaType, body));
        var (status, responseBody) = _responses.Dequeue();
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
        };
    }
}
