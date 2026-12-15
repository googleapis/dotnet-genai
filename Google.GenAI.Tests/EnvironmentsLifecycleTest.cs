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
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions;
using Google.GenAI.Interactions.Models.Components;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests
{
    [TestClass]
    public class EnvironmentsLifecycleTest
    {
        private class MockHttpClient : IGenAIHttpClient
        {
            public Func<HttpRequestMessage, Task<HttpResponseMessage>> Handler { get; set; } =
                _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

            public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();

            public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
            {
                Requests.Add(request);
                return await Handler(request);
            }

            public Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
            {
                var clone = new HttpRequestMessage(request.Method, request.RequestUri);
                if (request.Content != null)
                {
                    clone.Content = request.Content;
                }
                foreach (var header in request.Headers)
                {
                    clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
                return Task.FromResult(clone);
            }
        }

        [TestMethod]
        public void Client_Exposes_Environments_Files()
        {
            var client = new Client(apiKey: "test-api-key");
            Assert.IsNotNull(client.Environments);
            Assert.IsNotNull(client.Environments.Files);
        }

        [TestMethod]
        public async Task EnvironmentsCrudLifecycle_Success()
        {
            var mockClient = new MockHttpClient();
            var envJson = "{\"id\": \"env-123\", \"name\": \"environments/env-123\", \"status\": \"active\", \"display_name\": \"Test Env\"}";
            var listJson = "{\"environments\": [{\"id\": \"env-123\", \"name\": \"environments/env-123\"}], \"next_page_token\": \"\"}";

            mockClient.Handler = (request) =>
            {
                var uri = request.RequestUri!.ToString();
                if (request.Method == HttpMethod.Post || request.Method == HttpMethod.Put)
                {
                    Assert.IsTrue(uri.Contains("/v1alpha/environments"));
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(envJson, Encoding.UTF8, "application/json")
                    });
                }
                else if (request.Method == HttpMethod.Get)
                {
                    if (uri.Contains("page_size="))
                    {
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(listJson, Encoding.UTF8, "application/json")
                        });
                    }
                    else
                    {
                        Assert.IsTrue(uri.EndsWith("/v1alpha/environments/env-123"));
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(envJson, Encoding.UTF8, "application/json")
                        });
                    }
                }
                else if (request.Method == HttpMethod.Delete)
                {
                    Assert.IsTrue(uri.EndsWith("/v1alpha/environments/env-123"));
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{}", Encoding.UTF8, "application/json")
                    });
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IEnvironments environments = new Google.GenAI.Interactions.Environments(SDKConfiguration.Create(sdkConfig));

            // 1. Create
            var createRes = await environments.CreateEnvironmentAsync(new Google.GenAI.Interactions.Models.Environments.CreateEnvironmentRequest());
            Assert.IsNotNull(createRes.EnvironmentResource);
            Assert.AreEqual("env-123", createRes.EnvironmentResource.Id);

            // 2. List
            var listRes = await environments.ListEnvironmentsAsync(new ListEnvironmentsOptions { PageSize = 10 });
            Assert.IsNotNull(listRes.ListEnvironmentsResponseValue);
            Assert.IsNotNull(listRes.ListEnvironmentsResponseValue.Environments);
            Assert.AreEqual(1, listRes.ListEnvironmentsResponseValue.Environments.Count);

            // 3. Get with clean ID
            var getRes = await environments.GetEnvironmentAsync("env-123");
            Assert.IsNotNull(getRes.EnvironmentResource);
            Assert.AreEqual("env-123", getRes.EnvironmentResource.Id);

            // 4. Get with 'environments/' prefix
            var getResPrefix = await environments.GetEnvironmentAsync("environments/env-123");
            Assert.IsNotNull(getResPrefix.EnvironmentResource);
            Assert.AreEqual("env-123", getResPrefix.EnvironmentResource.Id);

            // 5. Delete with clean ID
            var deleteRes = await environments.DeleteEnvironmentAsync("env-123");
            Assert.IsNotNull(deleteRes.Empty);

            // 6. Delete with 'environments/' prefix
            var deleteResPrefix = await environments.DeleteEnvironmentAsync("environments/env-123");
            Assert.IsNotNull(deleteResPrefix.Empty);
        }

        [TestMethod]
        public async Task EnvironmentsFilesLifecycle_Success()
        {
            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session123";
            var expectedBytes = Encoding.UTF8.GetBytes("File content for download");
            var listFilesJson = "{\"files\": [{\"name\": \"environments/env-123/files/test.txt\", \"path\": \"test.txt\", \"size_bytes\": 12}], \"next_page_token\": \"\"}";

            mockClient.Handler = async (request) =>
            {
                var uri = request.RequestUri!.ToString();
                if (request.Method == HttpMethod.Put)
                {
                    Assert.IsTrue(uri.Contains("/upload/v1alpha/environments/env-123/files/test.txt?overwrite=true&extract=false"));
                    Assert.AreEqual("resumable", request.Headers.GetValues("X-Goog-Upload-Protocol").FirstOrDefault());
                    Assert.AreEqual("start", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());
                    Assert.AreEqual("12", request.Headers.GetValues("X-Goog-Upload-Header-Content-Length").FirstOrDefault());
                    Assert.AreEqual("text/plain", request.Headers.GetValues("X-Goog-Upload-Header-Content-Type").FirstOrDefault());

                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("x-goog-upload-url", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return response;
                }
                else if (request.Method == HttpMethod.Post)
                {
                    Assert.AreEqual(uploadUrl, uri);
                    Assert.AreEqual("upload, finalize", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());
                    Assert.AreEqual("0", request.Headers.GetValues("X-Goog-Upload-Offset").FirstOrDefault());

                    var bytes = await request.Content!.ReadAsByteArrayAsync();
                    Assert.AreEqual("Hello World!", Encoding.UTF8.GetString(bytes));

                    var jsonResponse = "{\"name\": \"environments/env-123/files/test.txt\", \"path\": \"test.txt\", \"size_bytes\": 12}";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                    };
                }
                else if (request.Method == HttpMethod.Get)
                {
                    if (uri.Contains("alt=media"))
                    {
                        Assert.IsTrue(uri.Contains("/v1alpha/environments/env-123/files/test.txt?alt=media"));
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new ByteArrayContent(expectedBytes)
                        };
                    }
                    else
                    {
                        Assert.IsTrue(uri.Contains("/v1alpha/environments/env-123/files"));
                        Assert.IsFalse(uri.Contains("/files//"));
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(listFilesJson, Encoding.UTF8, "application/json")
                        };
                    }
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            // 1. Upload
            var contentBytes = Encoding.UTF8.GetBytes("Hello World!");
            var uploadResponse = await files.UploadAsync("env-123", "test.txt", contentBytes, new() { MimeType = "text/plain" });
            Assert.IsNotNull(uploadResponse.Files);
            Assert.IsNotNull(uploadResponse.Files.Files);
            Assert.AreEqual(1, uploadResponse.Files.Files.Count);
            Assert.AreEqual("environments/env-123/files/test.txt", uploadResponse.Files.Files[0].Name);
            Assert.AreEqual("test.txt", uploadResponse.Files.Files[0].Path);
            Assert.AreEqual("12", uploadResponse.Files.Files[0].SizeBytes);

            // 2. List with clean ID
            var listResponse = await files.ListAsync("env-123");
            Assert.IsNotNull(listResponse.GetEnvironmentFilesResponseValue);
            Assert.IsNotNull(listResponse.GetEnvironmentFilesResponseValue.Files);
            Assert.AreEqual(1, listResponse.GetEnvironmentFilesResponseValue.Files.Count);

            // 3. List with prefix
            var listResponsePrefix = await files.ListAsync("environments/env-123");
            Assert.IsNotNull(listResponsePrefix.GetEnvironmentFilesResponseValue);
            Assert.AreEqual(1, listResponsePrefix.GetEnvironmentFilesResponseValue.Files!.Count);

            // 4. Download with clean ID
            var downloadBytes = await files.DownloadAsync("env-123", "test.txt");
            CollectionAssert.AreEqual(expectedBytes, downloadBytes);

            // 5. Download with prefix
            var downloadBytesPrefix = await files.DownloadAsync("environments/env-123", "test.txt");
            CollectionAssert.AreEqual(expectedBytes, downloadBytesPrefix);
        }

        [TestMethod]
        public async Task UploadAsync_ExtractArchive_Success()
        {
            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session456";

            mockClient.Handler = (request) =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    Assert.IsTrue(request.RequestUri!.ToString().Contains("/upload/v1alpha/environments/test-env/files/archive.tar.gz?overwrite=true&extract=true"));
                    Assert.AreEqual("resumable", request.Headers.GetValues("X-Goog-Upload-Protocol").FirstOrDefault());
                    Assert.AreEqual("start", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());

                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return Task.FromResult(response);
                }
                else if (request.Method == HttpMethod.Post)
                {
                    Assert.AreEqual(uploadUrl, request.RequestUri!.ToString());
                    var jsonResponse = "{\"files\": [{\"name\": \"environments/test-env/files/a.txt\", \"path\": \"a.txt\", \"size_bytes\": 5}, {\"name\": \"environments/test-env/files/b.txt\", \"path\": \"b.txt\", \"size_bytes\": 10}]}";
                    var response = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                    };
                    return Task.FromResult(response);
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            var tempFile = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(tempFile, new byte[] { 1, 2, 3, 4 });
                var uploadResponse = await files.UploadAsync(
                    "test-env", "archive.tar.gz", tempFile, new() { Extract = true });

                Assert.IsNotNull(uploadResponse.Files);
                Assert.IsNotNull(uploadResponse.Files.Files);
                Assert.AreEqual(2, uploadResponse.Files.Files.Count);
                Assert.AreEqual("environments/test-env/files/a.txt", uploadResponse.Files.Files[0].Name);
                Assert.AreEqual("a.txt", uploadResponse.Files.Files[0].Path);
                Assert.AreEqual("5", uploadResponse.Files.Files[0].SizeBytes);
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }

        [TestMethod]
        public async Task UploadAsync_Stream_Success()
        {
            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session_stream";
            var streamContent = "Content from stream";
            var streamBytes = Encoding.UTF8.GetBytes(streamContent);

            mockClient.Handler = async (request) =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    Assert.AreEqual("resumable", request.Headers.GetValues("X-Goog-Upload-Protocol").FirstOrDefault());
                    Assert.AreEqual("start", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());
                    Assert.AreEqual(streamBytes.Length.ToString(), request.Headers.GetValues("X-Goog-Upload-Header-Content-Length").FirstOrDefault());

                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return response;
                }
                else if (request.Method == HttpMethod.Post)
                {
                    Assert.AreEqual(uploadUrl, request.RequestUri!.ToString());
                    Assert.AreEqual("upload, finalize", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());
                    Assert.AreEqual("0", request.Headers.GetValues("X-Goog-Upload-Offset").FirstOrDefault());

                    var readBytes = await request.Content!.ReadAsByteArrayAsync();
                    Assert.AreEqual(streamContent, Encoding.UTF8.GetString(readBytes));

                    var jsonResponse = "{\"files\": [{\"name\": \"environments/test-env/files/stream.txt\", \"path\": \"stream.txt\", \"size_bytes\": " + streamBytes.Length + "}]}";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            using var memStream = new MemoryStream(streamBytes);
            var uploadResponse = await files.UploadAsync(
                "test-env", "stream.txt", memStream, new() { SizeBytes = streamBytes.Length });
            Assert.IsNotNull(uploadResponse.Files);
            Assert.IsNotNull(uploadResponse.Files.Files);
            Assert.AreEqual(1, uploadResponse.Files.Files.Count);
            Assert.AreEqual("stream.txt", uploadResponse.Files.Files[0].Path);
        }

        [TestMethod]
        public async Task UploadAsync_ZeroBytes_Success()
        {
            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session_zero";

            mockClient.Handler = async (request) =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    Assert.AreEqual("0", request.Headers.GetValues("X-Goog-Upload-Header-Content-Length").FirstOrDefault());
                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return response;
                }
                else if (request.Method == HttpMethod.Post)
                {
                    Assert.AreEqual(uploadUrl, request.RequestUri!.ToString());
                    Assert.AreEqual("upload, finalize", request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault());
                    Assert.AreEqual("0", request.Headers.GetValues("X-Goog-Upload-Offset").FirstOrDefault());

                    var readBytes = await request.Content!.ReadAsByteArrayAsync();
                    Assert.AreEqual(0, readBytes.Length);

                    var jsonResponse = "{\"files\": [{\"name\": \"environments/test-env/files/empty.txt\", \"path\": \"empty.txt\", \"size_bytes\": 0}]}";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            var uploadResponse = await files.UploadAsync("test-env", "empty.txt", Array.Empty<byte>());
            Assert.IsNotNull(uploadResponse.Files);
            Assert.IsNotNull(uploadResponse.Files.Files);
            Assert.AreEqual(1, uploadResponse.Files.Files.Count);
        }

        [TestMethod]
        public async Task UploadAsync_MultiChunk_Success()
        {
            const int chunkSize = 8 * 1024 * 1024;
            const int totalSize = chunkSize + 1024 * 1024; // 9MB total (2 chunks)
            var payload = new byte[totalSize];
            for (int i = 0; i < totalSize; i++)
            {
                payload[i] = (byte)(i % 256);
            }

            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session_multichunk";
            var chunkCommands = new List<string>();
            var chunkOffsets = new List<string>();
            var chunkLengths = new List<int>();

            mockClient.Handler = async (request) =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    Assert.AreEqual(totalSize.ToString(), request.Headers.GetValues("X-Goog-Upload-Header-Content-Length").FirstOrDefault());
                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return response;
                }
                else if (request.Method == HttpMethod.Post)
                {
                    Assert.AreEqual(uploadUrl, request.RequestUri!.ToString());
                    var cmd = request.Headers.GetValues("X-Goog-Upload-Command").FirstOrDefault() ?? "";
                    var offset = request.Headers.GetValues("X-Goog-Upload-Offset").FirstOrDefault() ?? "";
                    var bytes = await request.Content!.ReadAsByteArrayAsync();

                    chunkCommands.Add(cmd);
                    chunkOffsets.Add(offset);
                    chunkLengths.Add(bytes.Length);

                    if (cmd == "upload, finalize")
                    {
                        var jsonResponse = "{\"files\": [{\"name\": \"environments/test-env/files/large.bin\", \"path\": \"large.bin\", \"size_bytes\": " + totalSize + "}]}";
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                        };
                    }

                    var activeResponse = new HttpResponseMessage(HttpStatusCode.OK);
                    activeResponse.Headers.Add("x-goog-upload-status", "active");
                    return activeResponse;
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            var uploadResponse = await files.UploadAsync("test-env", "large.bin", payload);
            Assert.IsNotNull(uploadResponse.Files);
            Assert.IsNotNull(uploadResponse.Files.Files);
            Assert.AreEqual(1, uploadResponse.Files.Files.Count);

            Assert.AreEqual(2, chunkCommands.Count);
            // Chunk 1
            Assert.AreEqual("upload", chunkCommands[0]);
            Assert.AreEqual("0", chunkOffsets[0]);
            Assert.AreEqual(chunkSize, chunkLengths[0]);

            // Chunk 2 (Final)
            Assert.AreEqual("upload, finalize", chunkCommands[1]);
            Assert.AreEqual("8388608", chunkOffsets[1]);
            Assert.AreEqual(1024 * 1024, chunkLengths[1]);
        }

        [TestMethod]
        public async Task DownloadStreamAsync_Success()
        {
            var mockClient = new MockHttpClient();
            var expectedBytes = Encoding.UTF8.GetBytes("Streamed download content");

            mockClient.Handler = (request) =>
            {
                if (request.Method == HttpMethod.Get && request.RequestUri!.ToString().Contains("alt=media"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(expectedBytes)
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            };

            var sdkConfig = new SDKConfig(mockClient)
            {
                ApiVersion = "v1alpha",
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            using var stream = await files.DownloadStreamAsync("test-env", "file.txt");
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            CollectionAssert.AreEqual(expectedBytes, ms.ToArray());
        }

        [TestMethod]
        public async Task UploadAsync_DefaultApiVersionFallback_UsesV1Beta()
        {
            var mockClient = new MockHttpClient();
            var uploadUrl = "https://upload.googleapis.com/upload/session_default_ver";

            mockClient.Handler = (request) =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    Assert.IsTrue(request.RequestUri!.ToString().Contains("/upload/v1beta/environments/test-env/files/test.txt"));
                    var response = new HttpResponseMessage(HttpStatusCode.OK);
                    response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                    response.Headers.Add("x-goog-upload-status", "active");
                    return Task.FromResult(response);
                }
                else if (request.Method == HttpMethod.Post)
                {
                    var jsonResponse = "{\"files\": [{\"name\": \"environments/test-env/files/test.txt\", \"path\": \"test.txt\", \"size_bytes\": 4}]}";
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            };

            // Notice: ApiVersion is not set on SDKConfig or Request
            var sdkConfig = new SDKConfig(mockClient)
            {
                ServerUrl = "https://generativelanguage.googleapis.com",
                SecuritySource = () => new Security { ApiKey = "test-key" }
            };
            Google.GenAI.Interactions.IFiles files = new Google.GenAI.Interactions.Files(SDKConfiguration.Create(sdkConfig));

            var uploadResponse = await files.UploadAsync("test-env", "test.txt", new byte[] { 1, 2, 3, 4 });
            Assert.IsNotNull(uploadResponse.Files);
            Assert.IsNotNull(uploadResponse.Files.Files);
            Assert.AreEqual(1, uploadResponse.Files.Files.Count);
        }
    }
}
