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
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Types;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests
{
  [TestClass]
  public class EnvironmentsTest
  {
    [TestMethod]
    public void TestClientExposesEnvironmentsAndTriggers()
    {
      using var client = new Client(apiKey: "test-api-key");
      Assert.IsNotNull(client.Environments);
      Assert.IsNotNull(client.Environments.Files);
      Assert.IsNotNull(client.Triggers);
      Assert.IsNotNull(client.Agents);
      Assert.IsNotNull(client.Webhooks);
      Assert.IsNotNull(client.Interactions);
    }

    private sealed class MockHttpHandler : HttpMessageHandler
    {
      public List<string> Requests { get; } = new List<string>();

      protected override Task<HttpResponseMessage> SendAsync(
          HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
      {
        lock (Requests)
        {
          Requests.Add(request.RequestUri?.ToString() ?? "");
        }

        var uri = request.RequestUri?.ToString() ?? "";
        if (uri.Contains("alt=media"))
        {
          var res = new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes("print('downloaded content')\n"))
          };
          res.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
          return Task.FromResult(res);
        }
        else
        {
          string json = "{\"files\":[{\"name\":\"main.py\",\"path\":\"workspace/src/main.py\",\"type\":\"file\",\"size_bytes\":\"128\"}],\"next_page_token\":\"token_next_123\"}";
          var res = new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
          };
          return Task.FromResult(res);
        }
      }
    }

    [TestMethod]
    public async Task TestEnvironmentsFilesListAndDownload()
    {
      var handler = new MockHttpHandler();
      using var client = new Client(
          apiKey: "test-api-key",
          httpOptions: new HttpOptions { BaseUrl = "https://mock.googleapis.com", ApiVersion = "v1beta" },
          clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler) }
      );

      // 2. Test ListAsync with options object, pagination, recursive
      var listOptions = new GetEnvironmentFilesOptions
      {
        Path = "/src",
        PageSize = 10,
        PageToken = "token_start",
        Recursive = true
      };
      var listRes2 = await client.Environments.Files.ListAsync("environments/env_123", listOptions);
      var page = listRes2.GetEnvironmentFilesResponseValue!;
      Assert.AreEqual("token_next_123", page.NextPageToken);
      Assert.AreEqual(1, page.Files!.Count);
      var file = page.Files[0];
      Assert.AreEqual("main.py", file.Name);
      Assert.AreEqual("workspace/src/main.py", file.Path);
      Assert.AreSame(Google.GenAI.Interactions.Models.Environments.EnvironmentFileType.File, file.Type);
      Assert.AreEqual("128", file.SizeBytes);
      Assert.IsNull(file.UnknownFields);
      Assert.AreEqual(1, handler.Requests.Count);
      Assert.AreEqual(
          "https://mock.googleapis.com/v1beta/environments/env_123/files/src?page_size=10&page_token=token_start&recursive=true",
          handler.Requests[0]);
    }

    [TestMethod]
    public async Task TestEnvironmentIdAcceptsResourceName()
    {
      var handler = new MockHttpHandler();
      using var client = new Client(
          apiKey: "test-api-key",
          httpOptions: new HttpOptions { BaseUrl = "https://mock.googleapis.com", ApiVersion = "v1beta" },
          clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler) }
      );

      await client.Environments.GetEnvironmentAsync("environments/env_123");
      await client.Environments.DeleteEnvironmentAsync("env_123");

      CollectionAssert.AreEqual(
          new[]
          {
            "https://mock.googleapis.com/v1beta/environments/env_123",
            "https://mock.googleapis.com/v1beta/environments/env_123",
          },
          handler.Requests);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("environments/")]
    [DataRow("..")]
    [DataRow("environments/..")]
    [DataRow("env/sub")]
    public async Task TestEnvironmentIdRejectsEmptyOrMultiSegmentIds(string id)
    {
      var handler = new MockHttpHandler();
      using var client = new Client(
          apiKey: "test-api-key",
          httpOptions: new HttpOptions { BaseUrl = "https://mock.googleapis.com", ApiVersion = "v1beta" },
          clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler) }
      );

      var getError = await Assert.ThrowsExceptionAsync<ArgumentException>(
          () => client.Environments.GetEnvironmentAsync(id));
      var deleteError = await Assert.ThrowsExceptionAsync<ArgumentException>(
          () => client.Environments.DeleteEnvironmentAsync(id));

      Assert.AreEqual("id", getError.ParamName);
      Assert.AreEqual("id", deleteError.ParamName);
      Assert.AreEqual(0, handler.Requests.Count);
    }

    private sealed class TrackedResponse : HttpResponseMessage
    {
      public TrackedResponse(string command) : base(HttpStatusCode.OK)
      {
        Command = command;
      }

      public string Command { get; }

      public bool Disposed { get; private set; }

      protected override void Dispose(bool disposing)
      {
        Disposed = true;
        base.Dispose(disposing);
      }
    }

    /// <summary>
    /// Answers the resumable upload protocol: the start request with an upload URL, each chunk with
    /// the uploaded file. Records every response with the command of its request.
    /// </summary>
    private sealed class UploadHandler : HttpMessageHandler
    {
      public List<TrackedResponse> Responses { get; } = new List<TrackedResponse>();

      protected override Task<HttpResponseMessage> SendAsync(
          HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
      {
        var response = new TrackedResponse(string.Join(",", request.Headers.GetValues("X-Goog-Upload-Command")));
        if (response.Command == "start")
        {
          response.Headers.Add("X-Goog-Upload-URL", "https://mock.googleapis.com/upload/session/1");
          response.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }
        else
        {
          response.Content = new StringContent(
              "{\"file\":{\"name\":\"main.py\",\"path\":\"workspace/src/main.py\",\"type\":\"file\"}}",
              Encoding.UTF8, "application/json");
        }
        Responses.Add(response);
        return Task.FromResult<HttpResponseMessage>(response);
      }
    }

    private static Client UploadClient(UploadHandler handler) => new Client(
        apiKey: "test-api-key",
        httpOptions: new HttpOptions { BaseUrl = "https://mock.googleapis.com", ApiVersion = "v1beta" },
        clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler) });

    [TestMethod]
    public async Task TestEnvironmentsFilesUploadDisposesIntermediateResponses()
    {
      var handler = new UploadHandler();
      using var client = UploadClient(handler);
      var content = new byte[8 * 1024 * 1024 + 1];

      var response = await client.Environments.Files.UploadAsync("environments/env_123", "src/main.py", content);

      CollectionAssert.AreEqual(new[] { "start", "upload", "upload, finalize" },
                                handler.Responses.ConvertAll(r => r.Command));
      Assert.AreEqual("main.py", response.Files!.Files![0].Name);
      Assert.AreSame(handler.Responses[2], response.HttpMeta.Response);
      CollectionAssert.AreEqual(new[] { true, true, false }, handler.Responses.ConvertAll(r => r.Disposed));
    }

    [TestMethod]
    public async Task TestEnvironmentsFilesUploadStreamShorterThanSizeThrows()
    {
      var handler = new UploadHandler();
      using var client = UploadClient(handler);
      using var stream = new MemoryStream(new byte[] { 1, 2, 3 });

      await Assert.ThrowsExceptionAsync<InvalidOperationException>(
          () => client.Environments.Files.UploadAsync("environments/env_123", "src/main.py", stream, new() { SizeBytes = 5 }));

      // Nothing is sent that the declared size does not account for, so no upload is finalized.
      CollectionAssert.AreEqual(new[] { "start" }, handler.Responses.ConvertAll(r => r.Command));
    }

    [TestMethod]
    public async Task UploadAsync_StreamEndsDuringLaterChunk_ThrowsAndDisposesResponses()
    {
      const int chunkBytes = 8 * 1024 * 1024;
      var handler = new UploadHandler();
      using var client = UploadClient(handler);
      using var stream = new MemoryStream(new byte[chunkBytes + 1]);

      await Assert.ThrowsExceptionAsync<InvalidOperationException>(
          () => client.Environments.Files.UploadAsync(
              "environments/env_123", "src/main.py", stream, new() { SizeBytes = chunkBytes + 5 }));

      CollectionAssert.AreEqual(new[] { "start", "upload" }, handler.Responses.ConvertAll(r => r.Command));
      CollectionAssert.AreEqual(new[] { true, true }, handler.Responses.ConvertAll(r => r.Disposed));
    }
  }
}
