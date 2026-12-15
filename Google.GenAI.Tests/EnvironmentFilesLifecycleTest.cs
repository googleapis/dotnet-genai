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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions;
using Google.GenAI.Interactions.Hooks;
using Google.GenAI.Interactions.Models.Errors;
using Google.GenAI.Interactions.Models.Requests;
using Google.GenAI.Interactions.Utils.Retries;
using Google.GenAI.Types;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using File = System.IO.File;

namespace Google.GenAI.Tests;

[TestClass]
public class EnvironmentFilesLifecycleTest
{
    private const int ChunkSize = 8 * 1024 * 1024;
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SdkTimeout = TimeSpan.FromMilliseconds(200);
    private static readonly Assembly SdkAssembly = typeof(Client).Assembly;
    private static readonly string? SdkFramework = SdkAssembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
    private static bool IsNetStandard => SdkFramework == ".NETStandard,Version=v2.0";

    [TestMethod]
    public void LoadsExpectedSdkAsset()
    {
        bool netStandardProject = typeof(EnvironmentFilesLifecycleTest).Assembly.GetName().Name ==
            "Google.GenAI.Netstandard2_0.Tests";
        Console.WriteLine($"SDK framework {SdkFramework}, location {SdkAssembly.Location}");
        Assert.AreEqual(netStandardProject ? ".NETStandard,Version=v2.0" : ".NETCoreApp,Version=v8.0", SdkFramework);
        if (!netStandardProject)
        {
            Assert.IsFalse(JsonSerializer.IsReflectionEnabledByDefault);
        }
    }

    [DataTestMethod]
    [DataRow("start")]
    [DataRow("empty chunk")]
    [DataRow("chunk")]
    [DataRow("metadata")]
    [DataRow("download")]
    public async Task CancelsPendingBodyRead(string phase)
    {
        using var cancellation = new CancellationTokenSource();
        using var content = new PendingContent();
        using var handler = new FileHandler(call => phase switch
        {
            "start" => new TrackedResponse(HttpStatusCode.InternalServerError, content),
            "download" => new TrackedResponse(HttpStatusCode.NotFound, content),
            _ when call.Command == "start" => Start(),
            "metadata" => new TrackedResponse(HttpStatusCode.OK, content),
            _ => new TrackedResponse(HttpStatusCode.ServiceUnavailable, content)
        });
        using var client = CreateClient(handler);
        var files = client.Environments.Files;
        using var stream = new ObservedStream(phase == "empty chunk" ? Array.Empty<byte>() : new byte[] { 1 });
        Task operation = phase == "download"
            ? files.DownloadAsync("env", "test.bin", cancellationToken: cancellation.Token)
            : files.UploadAsync("env", "test.bin", stream, cancellationToken: cancellation.Token);
        try
        {
            await content.Entered.Task.WaitAsync(Watchdog);
            Assert.AreEqual(IsNetStandard ? CancellationToken.None : cancellation.Token, content.ReadToken);
            cancellation.Cancel();
            await AssertCancelledAsync(operation, cancellation.Token);
            await content.Finished.Task.WaitAsync(Watchdog);
            Assert.IsTrue(content.Disposed);
            Assert.IsTrue(handler.Responses.All(response => response.Disposed));
            foreach (var call in handler.Calls)
            {
                AssertRequestDisposed(call.Request);
            }
            Assert.IsFalse(stream.Disposed);
        }
        finally
        {
            content.Release.TrySetResult(Stream.Null);
            await DrainAsync(operation);
        }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CancelsStreamAcquisitionAndReleasesLateCompletion(bool completesAfterCancellation)
    {
        using var cancellation = new CancellationTokenSource();
        using var content = new PendingContent(releaseOnDispose: !completesAfterCancellation);
        using var lateStream = new ObservedStream(new byte[] { 1 });
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, content));
        using var client = CreateClient(handler);
        var operation = client.Environments.Files.DownloadStreamAsync("env", "test.bin", cancellationToken: cancellation.Token);
        try
        {
            await content.Entered.Task.WaitAsync(Watchdog);
            Assert.AreEqual(IsNetStandard ? CancellationToken.None : cancellation.Token, content.ReadToken);
            cancellation.Cancel();
            await AssertCancelledAsync(operation, cancellation.Token);
            Assert.IsTrue(content.Disposed);
            AssertRequestDisposed(handler.Calls.Single().Request);
            if (completesAfterCancellation)
            {
                content.Release.TrySetResult(lateStream);
                if (IsNetStandard)
                {
                    await lateStream.Disposal.Task.WaitAsync(Watchdog);
                }
            }
            await content.Finished.Task.WaitAsync(Watchdog);
        }
        finally
        {
            content.Release.TrySetResult(lateStream);
            await DrainAsync(operation);
        }
    }

    [DataTestMethod]
    [DataRow("download", false)]
    [DataRow("metadata", false)]
    [DataRow("download", true)]
    [DataRow("start", true)]
    [DataRow("metadata", true)]
    public async Task ReaderFailuresKeepOriginalExceptionAndReleaseMessages(string phase, bool throwOnDispose)
    {
        using var content = new PendingContent(releaseOnDispose: false);
        using var handler = new FileHandler(call => call.Command == "start" && phase != "start"
            ? Start()
            : new TrackedResponse(phase == "start" ? HttpStatusCode.BadRequest : HttpStatusCode.OK, content)
            {
                DisposeFailure = throwOnDispose ? new ApplicationException("Response cleanup failed.") : null
            });
        using var client = CreateClient(handler);
        var files = client.Environments.Files;
        Task operation = phase == "download" ? files.DownloadStreamAsync("env", "test.bin")
            : files.UploadAsync("env", "test.bin", new byte[] { 1 });
        try
        {
            await content.Entered.Task.WaitAsync(Watchdog);
            var failure = new InvalidOperationException("Cannot read body.");
            content.Release.TrySetException(failure);
            Assert.AreSame(failure, await ReadFailureAsync(operation));
            Assert.IsTrue(content.Disposed);
            Assert.IsTrue(handler.Responses.All(response => response.DisposalCount == 1));
            foreach (var call in handler.Calls)
            {
                AssertRequestDisposed(call.Request);
            }
        }
        finally
        {
            content.Release.TrySetResult(Stream.Null);
            await DrainAsync(operation);
        }
    }

    [TestMethod]
    public async Task StreamAcquisitionCancellationDisposesResponseOnceWhenCleanupFinishesAcquisition()
    {
        using var cancellation = new CancellationTokenSource();
        using var content = new PendingAcquisitionContent();
        using var backing = new ObservedStream(new byte[] { 1 });
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, content)
        {
            BeforeDispose = () =>
            {
                if (IsNetStandard)
                {
                    content.Acquisition.TrySetResult(backing);
                }
            },
            DisposeFailure = new ApplicationException("Response cleanup failed.")
        });
        using var client = CreateClient(handler);
        var download = client.Environments.Files.DownloadStreamAsync("env", "test.bin", cancellationToken: cancellation.Token);
        try
        {
            await content.Entered.Task.WaitAsync(Watchdog);
            cancellation.Cancel();
            await AssertCancelledAsync(download, cancellation.Token);
            Assert.AreEqual(1, handler.Responses.Single().DisposalCount);
            AssertRequestDisposed(handler.Calls.Single().Request);
            if (IsNetStandard)
            {
                await backing.Disposal.Task.WaitAsync(Watchdog);
            }
        }
        finally
        {
            content.Acquisition.TrySetResult(backing);
            await DrainAsync(download);
        }
    }

    [DataTestMethod]
    [DataRow("start send")]
    [DataRow("start body")]
    [DataRow("chunk send")]
    [DataRow("chunk body")]
    [DataRow("metadata")]
    [DataRow("download send")]
    [DataRow("download body")]
    [DataRow("download stream")]
    public async Task SdkTimeoutStopsStalledTransfer(string phase)
    {
        using var content = new PendingContent();
        using var backing = new StalledStream();
        bool stallsSend = phase == "start send" || phase == "download send";
        using var handler = new FileHandler(
            call => phase switch
            {
                "start body" => new TrackedResponse(HttpStatusCode.InternalServerError, content),
                "download body" => new TrackedResponse(HttpStatusCode.NotFound, content),
                "download stream" => new TrackedResponse(HttpStatusCode.OK, new StreamContent(backing)),
                _ when call.Command == "start" => Start(),
                "chunk body" => new TrackedResponse(HttpStatusCode.ServiceUnavailable, content),
                _ => new TrackedResponse(HttpStatusCode.OK, content)
            },
            stall: call => stallsSend || phase == "chunk send" && call.Command != "start");
        var files = CreateInteractionsClient(handler, SdkTimeout).Environments.Files;
        Task operation = phase.StartsWith("download", StringComparison.Ordinal)
            ? files.DownloadAsync("env", "test.bin")
            : files.UploadAsync("env", "test.bin", new byte[] { 1 });
        try
        {
            await AssertTimedOutAsync(operation);
            Assert.AreEqual(phase.StartsWith("start", StringComparison.Ordinal) || phase.StartsWith("download", StringComparison.Ordinal) ? 1 : 2, handler.Calls.Count);
            Assert.IsTrue(handler.Responses.All(response => response.DisposalCount == 1));
            foreach (var call in handler.Calls)
            {
                AssertRequestDisposed(call.Request);
            }
            Assert.AreEqual(phase == "download stream", backing.Disposed);
        }
        finally
        {
            content.Release.TrySetResult(Stream.Null);
            await DrainAsync(operation);
        }
    }

    [TestMethod]
    public async Task SdkTimeoutAppliesToEachUploadRequest()
    {
        var timeout = TimeSpan.FromSeconds(1);
        using var handler = new FileHandler(
            call => call.Command == "start" ? Start() : Ok("{\"files\":[]}"),
            delay: TimeSpan.FromMilliseconds(600));
        var files = CreateInteractionsClient(handler, timeout).Environments.Files;

        var upload = await files.UploadAsync("env", "test.bin", new byte[] { 1 });

        DisposeMetadata(upload);
        Assert.AreEqual(2, handler.Calls.Count);
    }

    [DataTestMethod]
    [DataRow("async")]
    [DataRow("memory")]
    [DataRow("sync")]
    [DataRow("cancellation")]
    [DataRow("read cancellation")]
    public async Task DownloadStreamReadsShareTheRequestDeadline(string read)
    {
        using var cancellation = new CancellationTokenSource();
        using var readCancellation = new CancellationTokenSource();
        using var backing = new StalledStream();
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, new StreamContent(backing)));
        var files = CreateInteractionsClient(handler, read.EndsWith("cancellation") ? TimeSpan.FromMinutes(1) : SdkTimeout).Environments.Files;
        var stream = await files.DownloadStreamAsync("env", "test.bin", cancellationToken: cancellation.Token);
        try
        {
            var buffer = new byte[1];
            switch (read)
            {
                case "async":
                    await AssertTimedOutAsync(stream.ReadAsync(buffer, 0, 1));
                    break;
                case "memory":
                    await AssertTimedOutAsync(stream.ReadAsync(buffer.AsMemory()).AsTask());
                    break;
                case "sync":
                    await Task.Delay(SdkTimeout + SdkTimeout);
                    AssertTimeout(Assert.ThrowsException<TaskCanceledException>(() => stream.Read(buffer, 0, 1)));
                    break;
                case "cancellation":
                    var pending = stream.ReadAsync(buffer, 0, 1);
                    cancellation.Cancel();
                    var error = RequireType<OperationCanceledException>(await ReadFailureAsync(pending));
                    Assert.IsNotInstanceOfType<TimeoutException>(error.InnerException);
                    Assert.AreEqual(cancellation.Token, error.CancellationToken);
                    break;
                default:
                    var pendingRead = stream.ReadAsync(buffer, 0, 1, readCancellation.Token);
                    readCancellation.Cancel();
                    var readError = RequireType<OperationCanceledException>(await ReadFailureAsync(pendingRead));
                    Assert.IsNotInstanceOfType<TimeoutException>(readError.InnerException);
                    Assert.AreEqual(readCancellation.Token, readError.CancellationToken);
                    break;
            }
            Assert.IsFalse(handler.Responses.Single().Disposed);
        }
        finally
        {
            await stream.DisposeAsync();
        }
        Assert.IsTrue(backing.Disposed);
        Assert.AreEqual(1, handler.Responses.Single().DisposalCount);
        AssertRequestDisposed(handler.Calls.Single().Request);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DownloadStreamKeepsResponseLiveUntilDisposed(bool disposeAsync)
    {
        using var backing = new ObservedStream(new byte[] { 10, 20, 30 });
        using var content = new StreamContent(backing);
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, content));
        using var client = CreateClient(handler);
        var result = await client.Environments.Files.DownloadStreamAsync("env", "/test.bin");
        try
        {
            Assert.IsTrue(result.CanRead);
            Assert.IsTrue(result.CanSeek);
            Assert.AreEqual(3L, result.Length);
            Assert.AreEqual(1L, result.Seek(1, SeekOrigin.Begin));
            var read = new byte[1];
            Assert.AreEqual(1, await result.ReadAsync(read.AsMemory()));
            Assert.AreEqual((byte)20, read[0]);
            Assert.AreEqual(30, result.ReadByte());
            Assert.IsFalse(handler.Responses.Single().Disposed);
        }
        finally
        {
            if (disposeAsync)
            {
                await result.DisposeAsync();
            }
            else
            {
                result.Dispose();
            }
        }
        Assert.IsTrue(backing.Disposed);
        await result.DisposeAsync();
        result.Dispose();
        Assert.AreEqual(1, handler.Responses.Single().DisposalCount);
        AssertRequestDisposed(handler.Calls.Single().Request);
    }

    [DataTestMethod]
    [DataRow("success", false)]
    [DataRow("exception", false)]
    [DataRow("cancellation", false)]
    [DataRow("success", true)]
    [DataRow("exception", true)]
    [DataRow("cancellation", true)]
    public async Task DownloadCopyPreservesDataFailureAndOwnership(string outcome, bool throwOnDispose)
    {
        using var cancellation = new CancellationTokenSource();
        using var backing = new CopyStream(new byte[] { 1, 2, 3 }, outcome);
        var cleanupFailure = new ApplicationException("Response cleanup failed.");
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, new StreamContent(backing))
        {
            DisposeFailure = throwOnDispose ? cleanupFailure : null
        });
        using var client = CreateClient(handler);
        var operation = client.Environments.Files.DownloadAsync("env", "test.bin", cancellationToken: cancellation.Token);
        try
        {
            await backing.Entered.Task.WaitAsync(Watchdog);
            Assert.AreEqual(cancellation.Token, backing.CopyToken);
            if (outcome == "success")
            {
                if (throwOnDispose)
                {
                    Assert.AreSame(cleanupFailure, await ReadFailureAsync(operation));
                }
                else
                {
                    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, await operation);
                }
            }
            else if (outcome == "exception")
            {
                Assert.AreSame(backing.Failure, await ReadFailureAsync(operation));
            }
            else
            {
                cancellation.Cancel();
                await AssertCancelledAsync(operation, cancellation.Token);
            }
            Assert.IsTrue(backing.Disposed);
            Assert.AreEqual(1, handler.Responses.Single().DisposalCount);
            AssertRequestDisposed(handler.Calls.Single().Request);
        }
        finally
        {
            cancellation.Cancel();
            backing.Release.TrySetResult(true);
            await DrainAsync(operation);
        }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RequestCleanupPreservesHookOrTransportFailure(bool hookFails)
    {
        var failure = new HttpRequestException("Request failed.");
        using var requestContent = new ObservedContent { DisposeFailure = new ApplicationException("Request cleanup failed.") };
        using var handler = new FileHandler(_ => throw failure);
        using var client = CreateClient(handler);
        var files = (Google.GenAI.Interactions.Files)client.Environments.Files;
        files.SDKConfiguration.Hooks.RegisterBeforeRequestHook(new RequestHook(request =>
        {
            request.Content = requestContent;
            return hookFails ? throw failure : request;
        }));
        var error = await ReadFailureAsync(files.UploadAsync("env", "test.bin", new byte[] { 1 }));
        Assert.AreSame(failure, hookFails ? error.InnerException : error);
        Assert.IsTrue(requestContent.Disposed);
        Assert.AreEqual(hookFails ? 0 : 1, handler.Calls.Count);
    }

    [TestMethod]
    public async Task DownloadStreamDisposesRequestWhenResponseCleanupFails()
    {
        var failure = new ApplicationException("Response cleanup failed.");
        using var requestContent = new ObservedContent { DisposeFailure = new IOException("Request cleanup failed.") };
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.OK, new ByteArrayContent(new byte[] { 1 }))
        {
            DisposeFailure = failure
        });
        using var client = CreateClient(handler);
        var files = (Google.GenAI.Interactions.Files)client.Environments.Files;
        files.SDKConfiguration.Hooks.RegisterBeforeRequestHook(new RequestHook(request =>
        {
            request.Content = requestContent;
            return request;
        }));
        var stream = await files.DownloadStreamAsync("env", "test.bin");
        Assert.AreSame(failure, Assert.ThrowsException<ApplicationException>(() => stream.Dispose()));
        Assert.IsFalse(stream.CanRead);
        Assert.IsTrue(requestContent.Disposed);
        await stream.DisposeAsync();
        Assert.AreEqual(1, handler.Responses.Single().DisposalCount);
    }

    [TestMethod]
    public async Task ListAsyncWithEmptyPathListsEnvironmentRoot()
    {
        using var handler = new FileHandler(_ => new TrackedResponse(
            HttpStatusCode.OK,
            new StringContent("{\"files\":[]}", System.Text.Encoding.UTF8, "application/json")));
        using var client = CreateClient(handler);

        await client.Environments.Files.ListAsync("environments/env-1", new() { Path = "" });

        Assert.AreEqual(
            "https://example.test/v1beta/environments/env-1/files",
            handler.Calls.Single().Request.RequestUri!.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAsyncWithNullPathListsEnvironmentRoot()
    {
        using var handler = new FileHandler(_ => new TrackedResponse(
            HttpStatusCode.OK,
            new StringContent("{\"files\":[]}", System.Text.Encoding.UTF8, "application/json")));
        using var client = CreateClient(handler);
        string? path = null;

        await client.Environments.Files.ListAsync("environments/env-1", new() { Path = path });

        Assert.AreEqual(
            "https://example.test/v1beta/environments/env-1/files",
            handler.Calls.Single().Request.RequestUri!.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAsyncRootAcceptsNullLiteralAndTargetTypedOptions()
    {
        using var handler = new FileHandler(_ => new TrackedResponse(
            HttpStatusCode.OK,
            new StringContent("{\"files\":[]}", System.Text.Encoding.UTF8, "application/json")));
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        await files.ListAsync("environments/env-1", null);
        await files.ListAsync("environments/env-1", new() { Path = "", PageSize = 2 });
        await files.ListAsync("environments/env-1", new() { Path = null, PageToken = "next", Recursive = true });

        CollectionAssert.AreEqual(
            new[]
            {
                "https://example.test/v1beta/environments/env-1/files",
                "https://example.test/v1beta/environments/env-1/files?page_size=2",
                "https://example.test/v1beta/environments/env-1/files?page_token=next&recursive=true",
            },
            handler.Calls.Select(call => call.Request.RequestUri!.AbsoluteUri).ToArray());
    }

    [TestMethod]
    public async Task ListAsyncSendsOptionsApiVersion()
    {
        using var handler = new FileHandler(_ => new TrackedResponse(
            HttpStatusCode.OK,
            new StringContent("{\"files\":[]}", System.Text.Encoding.UTF8, "application/json")));
        using var client = CreateClient(handler);

        await client.Environments.Files.ListAsync(
            "environments/env-1", new GetEnvironmentFilesOptions { Path = "src", ApiVersion = "v1alpha", PageSize = 1 });

        Assert.AreEqual(
            "https://example.test/v1alpha/environments/env-1/files/src?page_size=1",
            handler.Calls.Single().Request.RequestUri!.AbsoluteUri);
    }

    [DataTestMethod]
    [DataRow("", null, "environment")]
    [DataRow("environments/", null, "environment")]
    [DataRow("env/sub", "src", "environment")]
    [DataRow("env-1", "/a/b/", "options")]
    [DataRow("env-1", "a/../b", "options")]
    public async Task ListAsyncNamesTheInvalidParameter(string environment, string? path, string paramName)
    {
        using var handler = new FileHandler(_ => Start());
        using var client = CreateClient(handler);

        var error = await Assert.ThrowsExceptionAsync<ArgumentException>(
            () => client.Environments.Files.ListAsync(environment, new() { Path = path }));

        Assert.AreEqual(paramName, error.ParamName);
        Assert.AreEqual(0, handler.Calls.Count);
    }

    [DataTestMethod]
    [DataRow(null, "test.bin", "environment")]
    [DataRow("env", null, "path")]
    public async Task DownloadThrowsArgumentNullExceptionForNullArguments(string? environment, string? path, string paramName)
    {
        using var handler = new FileHandler(_ => Start());
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        var streamError = await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => files.DownloadStreamAsync(environment!, path!));
        var bytesError = await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => files.DownloadAsync(environment!, path!));

        Assert.AreEqual(paramName, streamError.ParamName);
        Assert.AreEqual(paramName, bytesError.ParamName);
        Assert.AreEqual(0, handler.Calls.Count);
    }

    [DataTestMethod]
    [DataRow("", "test.bin", "environment")]
    [DataRow("env", "", "path")]
    public async Task DownloadThrowsArgumentExceptionForEmptyArguments(string environment, string path, string paramName)
    {
        using var handler = new FileHandler(_ => Start());
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        var streamError = await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.DownloadStreamAsync(environment, path));
        var bytesError = await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.DownloadAsync(environment, path));

        Assert.AreEqual(paramName, streamError.ParamName);
        Assert.AreEqual(paramName, bytesError.ParamName);
        Assert.AreEqual(0, handler.Calls.Count);
    }

    [TestMethod]
    public void UploadAndDownloadFollowParamsObjectSignatureConvention()
    {
        foreach (var type in new[] { typeof(IFiles), typeof(Google.GenAI.Interactions.Files) })
        {
            var uploads = type.GetMethods().Where(m => m.Name == nameof(IFiles.UploadAsync)).ToArray();
            Assert.AreEqual(3, uploads.Length);
            CollectionAssert.AreEquivalent(
                new[] { typeof(string), typeof(byte[]), typeof(Stream) },
                uploads.Select(m => m.GetParameters()[2].ParameterType).ToArray());
            foreach (var upload in uploads)
            {
                var p = upload.GetParameters();
                Assert.AreEqual(5, p.Length);
                Assert.AreEqual(typeof(string), p[0].ParameterType);
                Assert.AreEqual(typeof(string), p[1].ParameterType);
                Assert.AreEqual(typeof(UploadEnvironmentFileOptions), p[3].ParameterType);
                Assert.IsTrue(p[3].IsOptional);
                Assert.AreEqual(typeof(CancellationToken), p[4].ParameterType);
                Assert.AreEqual("cancellationToken", p[4].Name);
                Assert.IsTrue(p[4].IsOptional);
            }

            foreach (var name in new[] { nameof(IFiles.DownloadAsync), nameof(IFiles.DownloadStreamAsync) })
            {
                var method = type.GetMethods().Single(m => m.Name == name);
                var p = method.GetParameters();
                Assert.AreEqual(4, p.Length);
                Assert.AreEqual(typeof(string), p[0].ParameterType);
                Assert.AreEqual(typeof(string), p[1].ParameterType);
                Assert.AreEqual(typeof(DownloadEnvironmentFileOptions), p[2].ParameterType);
                Assert.IsTrue(p[2].IsOptional);
                Assert.AreEqual(typeof(CancellationToken), p[3].ParameterType);
                Assert.AreEqual("cancellationToken", p[3].Name);
                Assert.IsTrue(p[3].IsOptional);
            }
        }
    }

    [DataTestMethod]
    [DataRow(false, "start")]
    [DataRow(false, "chunk")]
    [DataRow(false, "lost finalize")]
    [DataRow(true, "chunk")]
    [DataRow(true, "lost finalize")]
    public async Task UploadSendsChunksOnceEvenWithRetriesConfigured(bool configureRetries, string failure)
    {
        var disconnect = new HttpRequestException("Connection interrupted.");
        int acceptedFinal = 0;
        using var handler = new FileHandler(call =>
        {
            if (call.Command == "start")
            {
                return failure == "start" ? throw disconnect : Start();
            }
            if (failure == "lost finalize")
            {
                acceptedFinal++;
                throw disconnect;
            }
            return new TrackedResponse(HttpStatusCode.ServiceUnavailable, new StringContent("retry later"));
        });
        using var client = CreateClient(handler, configureRetries);
        using var source = new ObservedStream(new byte[failure == "chunk" ? ChunkSize + 1 : 1]);
        var error = await ReadFailureAsync(client.Environments.Files.UploadAsync("env", "test.bin", source));
        Assert.AreEqual(HttpMethod.Put, handler.Calls.First().Request.Method);
        Assert.AreEqual("start", handler.Calls.First().Command);
        Assert.AreEqual(failure == "start" ? 1 : 2, handler.Calls.Count);
        if (failure != "start")
        {
            var chunk = handler.Calls[1];
            Assert.AreEqual(HttpMethod.Post, chunk.Request.Method);
            Assert.AreEqual(failure == "chunk" ? "upload" : "upload, finalize", chunk.Command);
            Assert.AreEqual("0", chunk.Offset);
            Assert.AreEqual(failure == "chunk" ? ChunkSize : 1, chunk.Bytes.Length);
            Assert.IsTrue(handler.Responses[0].Disposed);
        }
        if (failure == "chunk")
        {
            var apiError = RequireType<InteractionsApiException>(error);
            await AssertLiveErrorAsync(apiError, handler, HttpStatusCode.ServiceUnavailable, "retry later");
        }
        else
        {
            Assert.AreSame(disconnect, error);
            AssertRequestDisposed(handler.Calls.Last().Request);
        }
        Assert.AreEqual(failure == "lost finalize" ? 1 : 0, acceptedFinal);
        Assert.IsFalse(source.Disposed);
    }

    [DataTestMethod]
    [DataRow("status", false)]
    [DataRow("connection", false)]
    [DataRow("status", true)]
    [DataRow("connection", true)]
    public async Task UploadHandshakeRetriesWhenRetryConfigIsSet(string failure, bool perCallOption)
    {
        int startAttempts = 0;
        using var handler = new FileHandler(call =>
        {
            if (call.Command == "start")
            {
                startAttempts++;
                if (startAttempts == 1)
                {
                    return failure == "connection"
                        ? throw new HttpRequestException("transient connect error")
                        : new TrackedResponse(HttpStatusCode.ServiceUnavailable, new StringContent("busy"));
                }
                return Start();
            }
            return Ok("{\"files\":[]}");
        });
        using var client = CreateClient(handler, retries: !perCallOption);
        var options = perCallOption
            ? new UploadEnvironmentFileOptions { RetryConfig = FastRetryConfig() }
            : null;

        var response = await client.Environments.Files.UploadAsync("env", "test.bin", new byte[] { 1 }, options);
        try
        {
            Assert.AreEqual(2, startAttempts);
            Assert.AreEqual(3, handler.Calls.Count);
            Assert.IsTrue(handler.Responses.Take(handler.Responses.Count - 1).All(r => r.Disposed));
            AssertRequestDisposed(handler.Calls[0].Request);
            AssertRequestDisposed(handler.Calls[1].Request);
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [DataTestMethod]
    [DataRow("status", false)]
    [DataRow("connection", false)]
    [DataRow("status", true)]
    [DataRow("connection", true)]
    public async Task DownloadRetriesWhenRetryConfigIsSet(string failure, bool perCallOption)
    {
        int attempts = 0;
        using var handler = new FileHandler(_ =>
        {
            attempts++;
            if (attempts == 1)
            {
                return failure == "connection"
                    ? throw new HttpRequestException("transient connect error")
                    : new TrackedResponse(HttpStatusCode.ServiceUnavailable, new StringContent("busy"));
            }
            return new TrackedResponse(HttpStatusCode.OK, new ByteArrayContent(new byte[] { 7, 8, 9 }));
        });
        using var client = CreateClient(handler, retries: !perCallOption);
        var options = perCallOption
            ? new DownloadEnvironmentFileOptions { RetryConfig = FastRetryConfig() }
            : null;

        var bytes = await client.Environments.Files.DownloadAsync("env", "test.bin", options);
        CollectionAssert.AreEqual(new byte[] { 7, 8, 9 }, bytes);
        Assert.AreEqual(2, attempts);
        Assert.IsTrue(handler.Responses.All(r => r.DisposalCount == 1));
        Assert.IsTrue(handler.Calls.All(c => { AssertRequestDisposed(c.Request); return true; }));
    }

    [DataTestMethod]
    [DataRow("upload")]
    [DataRow("download")]
    public async Task PerCallOptionsTimeoutOverridesSdkTimeout(string operationKind)
    {
        using var handler = new FileHandler(
            call => call.Command == "start" ? Start() : Ok("{\"files\":[]}"),
            stall: _ => true);
        var files = CreateInteractionsClient(handler, TimeSpan.FromMinutes(1)).Environments.Files;

        Task operation = operationKind == "download"
            ? files.DownloadAsync("env", "test.bin", new DownloadEnvironmentFileOptions { Timeout = SdkTimeout })
            : files.UploadAsync("env", "test.bin", new byte[] { 1 }, new UploadEnvironmentFileOptions { Timeout = SdkTimeout });

        await AssertTimedOutAsync(operation);
        Assert.AreEqual(1, handler.Calls.Count);
        AssertRequestDisposed(handler.Calls.Single().Request);
    }

    [DataTestMethod]
    [DataRow("upload")]
    [DataRow("download")]
    public async Task PerCallInfiniteTimeoutDisablesShortSdkTimeout(string operationKind)
    {
        using var handler = new FileHandler(
            call => operationKind == "download"
                ? new TrackedResponse(HttpStatusCode.OK, new ByteArrayContent(new byte[] { 42 }))
                : (call.Command == "start" ? Start() : Ok("{\"files\":[]}")),
            delay: TimeSpan.FromMilliseconds(350));
        var files = CreateInteractionsClient(handler, SdkTimeout).Environments.Files;

        if (operationKind == "download")
        {
            var bytes = await files.DownloadAsync(
                "env", "test.bin", new DownloadEnvironmentFileOptions { Timeout = Timeout.InfiniteTimeSpan });
            CollectionAssert.AreEqual(new byte[] { 42 }, bytes);
        }
        else
        {
            var upload = await files.UploadAsync(
                "env", "test.bin", new byte[] { 1 }, new UploadEnvironmentFileOptions { Timeout = Timeout.InfiniteTimeSpan });
            DisposeMetadata(upload);
        }
    }

    [DataTestMethod]
    [DataRow("upload")]
    [DataRow("download")]
    public async Task InvalidOptionsTimeoutIsRejectedBeforeSending(string operationKind)
    {
        using var handler = new FileHandler(_ => throw new InvalidOperationException("Unexpected HTTP send."));
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        Task operation = operationKind == "download"
            ? files.DownloadStreamAsync("env", "test.bin", new DownloadEnvironmentFileOptions { Timeout = TimeSpan.Zero })
            : files.UploadAsync("env", "test.bin", new byte[] { 1 }, new UploadEnvironmentFileOptions { Timeout = TimeSpan.Zero });

        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => operation);
        Assert.AreEqual(0, handler.Calls.Count);
    }

    [DataTestMethod]
    [DataRow("path")]
    [DataRow("hook")]
    [DataRow("transport")]
    [DataRow("status")]
    [DataRow("missing URL")]
    [DataRow("cancel")]
    public async Task UploadClosesOwnedFileOnEarlyFailure(string failure)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[] { 1 });
            using (File.OpenRead(path))
            {
                Assert.ThrowsException<IOException>(() => AssertExclusiveFileAccess(path));
            }

            using var cancellation = new CancellationTokenSource();
            using var pending = new PendingContent();
            using var handler = new FileHandler(_ => failure switch
            {
                "transport" => throw new HttpRequestException("Connection interrupted."),
                "status" => new TrackedResponse(HttpStatusCode.InternalServerError, new StringContent("server failed")),
                "cancel" => new TrackedResponse(HttpStatusCode.InternalServerError, pending),
                _ => new TrackedResponse(HttpStatusCode.OK)
            });
            using var client = CreateClient(handler);
            var files = (Google.GenAI.Interactions.Files)client.Environments.Files;
            if (failure == "hook")
            {
                files.SDKConfiguration.Hooks.RegisterBeforeRequestHook(new RequestHook(
                    _ => throw new IOException("Cannot prepare request.")));
            }
            var destination = failure == "path" ? "///" : "test.bin";
            var operation = files.UploadAsync("env", destination, path, cancellationToken: cancellation.Token);
            try
            {
                if (failure == "cancel")
                {
                    await pending.Entered.Task.WaitAsync(Watchdog);
                    cancellation.Cancel();
                    await AssertCancelledAsync(operation, cancellation.Token);
                }
                else
                {
                    var error = await ReadFailureAsync(operation);
                    switch (failure)
                    {
                        case "path":
                            Assert.IsInstanceOfType<ArgumentException>(error);
                            break;
                        case "hook":
                            Assert.IsInstanceOfType<IOException>(error.InnerException);
                            break;
                        case "transport":
                            Assert.IsInstanceOfType<HttpRequestException>(error);
                            break;
                        case "status":
                            await AssertLiveErrorAsync(RequireType<InteractionsApiException>(error),
                                handler, HttpStatusCode.InternalServerError, "server failed");
                            break;
                        case "missing URL":
                            Assert.IsInstanceOfType<InvalidOperationException>(error);
                            Assert.IsTrue(handler.Responses.Single().Disposed);
                            AssertRequestDisposed(handler.Calls.Single().Request);
                            break;
                    }
                }
                AssertExclusiveFileAccess(path);
            }
            finally
            {
                pending.Release.TrySetResult(Stream.Null);
                await DrainAsync(operation);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DisposesOriginalAndKeepsHookReplacementContentLive(bool shareContent)
    {
        using var originalContent = new ObservedContent();
        using var replacementContent = new ObservedContent();
        using var handler = new FileHandler(_ => new TrackedResponse(HttpStatusCode.NotFound, new StringContent("gone")));
        using var client = CreateClient(handler);
        var files = (Google.GenAI.Interactions.Files)client.Environments.Files;
        HttpRequestMessage? original = null;
        HttpRequestMessage? replacement = null;
        files.SDKConfiguration.Hooks.RegisterBeforeRequestHook(new RequestHook(request =>
        {
            original = request;
            request.Content = originalContent;
            replacement = new HttpRequestMessage(request.Method, request.RequestUri)
            {
                Content = shareContent ? originalContent : replacementContent
            };
            return replacement;
        }));
        try
        {
            var error = RequireType<InteractionsApiException>(
                await ReadFailureAsync(files.DownloadStreamAsync("env", "test.bin")));
            AssertRequestDisposed(original!);
            Assert.AreSame(replacement, error.Request);
            Assert.AreEqual(!shareContent, originalContent.Disposed);
            Assert.IsFalse(replacementContent.Disposed);
            await AssertLiveErrorAsync(error, handler, HttpStatusCode.NotFound, "gone");
            error.Request.Dispose();
            Assert.IsTrue((shareContent ? originalContent : replacementContent).Disposed);
        }
        finally
        {
            original?.Dispose();
            replacement?.Dispose();
        }
    }

    [TestMethod]
    public async Task UploadSendsPartialNonSeekableReadsWithExactOffsets()
    {
        var bytes = new byte[ChunkSize + 1];
        new Random(12).NextBytes(bytes);
        using var source = new ObservedStream(bytes, seekable: false, maxRead: 64 * 1024);
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok("{}"));
        using var client = CreateClient(handler);
        var response = await client.Environments.Files.UploadAsync(
            "env", "test.bin", source, new UploadEnvironmentFileOptions { SizeBytes = bytes.LongLength });
        try
        {
            CollectionAssert.AreEqual(new[] { "start", "upload", "upload, finalize" }, handler.Calls.Select(call => call.Command).ToArray());
            CollectionAssert.AreEqual(new[] { "", "0", "8388608" }, handler.Calls.Select(call => call.Offset).ToArray());
            Assert.IsTrue(bytes.AsSpan(0, ChunkSize).SequenceEqual(handler.Calls[1].Bytes));
            Assert.IsTrue(bytes.AsSpan(ChunkSize).SequenceEqual(handler.Calls[2].Bytes));
            Assert.IsFalse(source.Disposed);
            Assert.IsTrue(handler.Responses[0].Disposed);
            Assert.IsTrue(handler.Responses[1].Disposed);
            Assert.IsFalse(handler.Responses[2].Disposed);
            AssertRequestDisposed(handler.Calls[0].Request);
            AssertRequestDisposed(handler.Calls[1].Request);
            Assert.AreSame(handler.Responses[2], response.HttpMeta.Response);
            Assert.AreSame(handler.Calls[2].Request, response.HttpMeta.Request);
            Assert.AreEqual("{}", await response.HttpMeta.Response.Content.ReadAsStringAsync());
            CollectionAssert.AreEqual(new[] { bytes[^1] }, await response.HttpMeta.Request.Content!.ReadAsByteArrayAsync());
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [TestMethod]
    public async Task UploadFromCurrentStreamPositionUsesSmallBuffer()
    {
        using var source = new ObservedStream(new byte[] { 1, 2, 3 });
        source.Position = 2;
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok("{}"));
        using var client = CreateClient(handler);
        var response = await client.Environments.Files.UploadAsync("env", "test.bin", source);
        try
        {
            Assert.AreEqual(1, source.BufferLength);
            Assert.AreEqual("1", handler.Calls[0].Request.Headers.GetValues("X-Goog-Upload-Header-Content-Length").Single());
            CollectionAssert.AreEqual(new byte[] { 3 }, handler.Calls[1].Bytes);
            Assert.IsFalse(source.Disposed);
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UploadRejectsUnusableLengthsBeforeSending(bool negative)
    {
        using var source = new ObservedStream(new byte[] { 1 }, seekable: false);
        using var handler = new FileHandler(_ => throw new InvalidOperationException("Unexpected HTTP send."));
        using var client = CreateClient(handler);
        Assert.IsInstanceOfType<ArgumentException>(await ReadFailureAsync(
            client.Environments.Files.UploadAsync(
                "env", "test.bin", source, new UploadEnvironmentFileOptions { SizeBytes = negative ? -1 : null })));
        Assert.AreEqual(0, handler.Calls.Count);
        Assert.IsFalse(source.Disposed);
    }

    [TestMethod]
    public async Task UploadZeroBytesSendsOneExplicitFinalize()
    {
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok(string.Empty));
        using var client = CreateClient(handler);
        var response = await client.Environments.Files.UploadAsync("env", "test.bin", Array.Empty<byte>());
        try
        {
            Assert.AreEqual(2, handler.Calls.Count);
            Assert.AreEqual("upload, finalize", handler.Calls[1].Command);
            Assert.AreEqual("0", handler.Calls[1].Offset);
            Assert.AreEqual(0, handler.Calls[1].Bytes.Length);
            Assert.IsNull(response.Files);
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [DataTestMethod]
    [DataRow("list", false)]
    [DataRow("wrapped", false)]
    [DataRow("bare", false)]
    [DataRow("list", true)]
    [DataRow("wrapped", true)]
    [DataRow("bare", true)]
    public async Task UploadBindsModeledSizesAndPreservesExtensions(string shape, bool salvage)
    {
        string name = salvage ? "{}" : "\"name\"";
        string file = "{\"name\":" + name + ",\"path\":\"test.bin\",\"size_bytes\":137,\"future\":{\"size_bytes\":7}}";
        string body = shape switch
        {
            "list" => "{\"files\":[" + file + ",{\"size_bytes\":\"42\"}],\"size_bytes\":9,\"file\":{\"size_bytes\":8}}",
            "wrapped" => "{\"file\":" + file + "}",
            _ => file
        };
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok(body));
        using var client = CreateClient(handler);
        var response = await client.Environments.Files.UploadAsync(
            "env", "test.bin", new byte[] { 1 }, cancellationToken: CancellationToken.None);
        try
        {
            var entries = response.Files!.Files!;
            Assert.AreEqual(shape == "list" ? 2 : 1, entries.Count);
            Assert.AreEqual("test.bin", entries[0].Path);
            Assert.AreEqual(salvage ? null : "name", entries[0].Name);
            Assert.AreEqual("137", entries[0].SizeBytes);
            Assert.AreEqual(7, entries[0].UnknownFields!["future"].GetProperty("size_bytes").GetInt32());
            if (shape == "list")
            {
                Assert.AreEqual("42", entries[1].SizeBytes);
                Assert.AreEqual(9, response.Files.UnknownFields!["size_bytes"].GetInt32());
                Assert.AreEqual(8, response.Files.UnknownFields!["file"].GetProperty("size_bytes").GetInt32());
            }
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [DataTestMethod]
    [DataRow("", false)]
    [DataRow("  ", false)]
    [DataRow("null", false)]
    [DataRow("{\"file\":null}", true)]
    [DataRow("{\"files\":null}", true)]
    public async Task UploadKeepsNullMetadataShapes(string body, bool hasEnvelope)
    {
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok(body));
        using var client = CreateClient(handler);
        var response = await client.Environments.Files.UploadAsync("env", "test.bin", new byte[] { 1 });
        try
        {
            Assert.AreEqual(hasEnvelope, response.Files != null);
            Assert.IsNull(response.Files?.Files);
        }
        finally
        {
            DisposeMetadata(response);
        }
    }

    [TestMethod]
    public async Task UploadKeepsEmptyListAndExplicitNullFields()
    {
        using var handler = new FileHandler(call => call.Command == "start" ? Start() : Ok(call.Bytes[0] == 1
            ? "{\"files\":[],\"future\":null}"
            : "{\"path\":\"test.bin\",\"name\":null,\"size_bytes\":null,\"future\":null}"));
        using var client = CreateClient(handler);
        var files = client.Environments.Files;
        var empty = await files.UploadAsync("env", "empty.bin", new byte[] { 1 });
        try
        {
            Assert.AreEqual(0, empty.Files!.Files!.Count);
            Assert.AreEqual(JsonValueKind.Null, empty.Files.UnknownFields!["future"].ValueKind);
        }
        finally
        {
            DisposeMetadata(empty);
        }

        var nullable = await files.UploadAsync("env", "test.bin", new byte[] { 2 });
        try
        {
            var file = nullable.Files!.Files!.Single();
            Assert.AreEqual("test.bin", file.Path);
            Assert.IsNull(file.Name);
            Assert.IsNull(file.SizeBytes);
            Assert.AreEqual(JsonValueKind.Null, file.UnknownFields!["future"].ValueKind);
        }
        finally
        {
            DisposeMetadata(nullable);
        }
    }

    [DataTestMethod]
    [DataRow(" {\"size_bytes\":1", true)]
    [DataRow(" [ {\"size_bytes\":1} ] ", true)]
    [DataRow(" {\"file\":3,\"size_bytes\":1} ", true)]
    [DataRow("invalid JSON", false)]
    public async Task UploadApiErrorsRetainOriginalBodyAndMetadata(string body, bool parsingError)
    {
        var status = parsingError ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable;
        using var handler = new FileHandler(call => call.Command == "start"
            ? Start() : new TrackedResponse(status, new StringContent(body)));
        using var client = CreateClient(handler);
        var error = RequireType<InteractionsApiException>(await ReadFailureAsync(
            client.Environments.Files.UploadAsync("env", "test.bin", new byte[] { 1 })));
        await AssertLiveErrorAsync(error, handler, status, body);
        if (parsingError)
        {
            Assert.IsInstanceOfType<JsonException>(error.InnerException);
        }
        else
        {
            Assert.IsNull(error.InnerException);
        }
    }

    [DataTestMethod]
    [DataRow("../other-env", "test.bin", null)]
    [DataRow("environments/..", "test.bin", null)]
    [DataRow("environments/", "test.bin", null)]
    [DataRow("env?overwrite=false", "test.bin", null)]
    [DataRow("env#frag", "test.bin", null)]
    [DataRow("env/sub", "test.bin", null)]
    [DataRow("env", "../secret.txt", null)]
    [DataRow("env", "dir/./secret.txt", null)]
    [DataRow("env", "dir/../secret.txt", null)]
    [DataRow("env", "dir/file.txt?overwrite=false", null)]
    [DataRow("env", "dir/file.txt#fragment", null)]
    [DataRow("env", "dir\\file.txt", null)]
    [DataRow("env", "dir//file.txt", null)]
    [DataRow("env", "test.bin", "v1beta/../admin")]
    [DataRow("env", "test.bin", "v1beta?foo=bar")]
    [DataRow("env", "test.bin", "v1beta#frag")]
    public async Task UploadAndDownloadRejectPathTraversalAndReservedDelimiters(string environment, string path, string? apiVersion)
    {
        using var handler = new FileHandler(_ => Start());
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.UploadAsync(
            environment, path, new byte[] { 1 },
            apiVersion == null ? null : new UploadEnvironmentFileOptions { ApiVersion = apiVersion }));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.DownloadStreamAsync(
            environment, path,
            apiVersion == null ? null : new DownloadEnvironmentFileOptions { ApiVersion = apiVersion }));
        if (apiVersion == null)
        {
            await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.ListAsync(environment, new() { Path = path }));
        }
        Assert.AreEqual(0, handler.Calls.Count);
    }

    [TestMethod]
    public async Task UploadAndDownloadEscapePathSegmentsWithoutUnescaping()
    {
        using var handler = new FileHandler(call => call.Command == "start"
            ? Start()
            : new TrackedResponse(HttpStatusCode.OK, new StringContent("{\"files\":[]}", System.Text.Encoding.UTF8, "application/json")));
        using var client = CreateClient(handler);
        var files = client.Environments.Files;

        var upload = await files.UploadAsync("env 1", "dir/my file%20name.txt", new byte[] { 1 });
        DisposeMetadata(upload);

        using var download = await files.DownloadStreamAsync("env 1", "dir/my file%20name.txt");
        await files.ListAsync("env 1", new() { Path = "dir/my file%20name.txt" });

        Assert.AreEqual(
            "https://example.test/upload/v1beta/environments/env%201/files/dir/my%20file%2520name.txt?overwrite=true&extract=false",
            handler.Calls[0].Request.RequestUri!.AbsoluteUri);
        Assert.AreEqual(
            "https://example.test/v1beta/environments/env%201/files/dir/my%20file%2520name.txt?alt=media",
            handler.Calls[2].Request.RequestUri!.AbsoluteUri);
        Assert.AreEqual(
            "https://example.test/v1beta/environments/env%201/files/dir/my%20file%2520name.txt",
            handler.Calls[3].Request.RequestUri!.AbsoluteUri);
    }

    [DataTestMethod]
    [DataRow("https://example.test", "http://example.test/upload/session")]
    [DataRow("https://example.test", "https://evil.example/upload/session")]
    [DataRow("https://example.test", "https://example.test:8443/upload/session")]
    [DataRow("https://example.test", "https://user:pass@example.test/upload/session")]
    [DataRow("https://example.test", "file:///etc/passwd")]
    [DataRow("https://example.test", "/upload/session")]
    [DataRow("https://example.test", "http://169.254.169.254/latest/meta-data")]
    [DataRow("https://generativelanguage.googleapis.com", "http://upload.googleapis.com/upload/session")]
    [DataRow("https://generativelanguage.googleapis.com", "https://upload.googleapis.com:8443/upload/session")]
    [DataRow("https://generativelanguage.googleapis.com", "https://evil.googleapis.com.attacker.test/upload/session")]
    [DataRow("http://127.0.0.1:8080", "http://127.0.0.1:9999/upload/session")]
    public async Task UploadRejectsUntrustedUploadUrls(string baseUrl, string uploadUrl)
    {
        using var handler = new FileHandler(_ =>
        {
            var response = new TrackedResponse(HttpStatusCode.OK);
            response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
            return response;
        });
        using var client = new Client(
            enterprise: false,
            apiKey: "test-key",
            httpOptions: new HttpOptions { BaseUrl = baseUrl },
            clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler, disposeHandler: false) });

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => client.Environments.Files.UploadAsync("env", "test.bin", new byte[] { 1 }));
        Assert.AreEqual(1, handler.Calls.Count);
    }

    [DataTestMethod]
    [DataRow("https://generativelanguage.googleapis.com", "https://upload.googleapis.com/upload/session")]
    [DataRow("http://127.0.0.1:8080", "http://127.0.0.1:8080/upload/session")]
    public async Task UploadAllowsTrustedUploadUrls(string baseUrl, string uploadUrl)
    {
        using var handler = new FileHandler(call =>
        {
            if (call.Command == "start")
            {
                var response = new TrackedResponse(HttpStatusCode.OK);
                response.Headers.Add("X-Goog-Upload-URL", uploadUrl);
                return response;
            }
            return Ok("{\"files\":[]}");
        });
        using var client = new Client(
            enterprise: false,
            apiKey: "test-key",
            httpOptions: new HttpOptions { BaseUrl = baseUrl },
            clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler, disposeHandler: false) });

        var result = await client.Environments.Files.UploadAsync("env", "test.bin", new byte[] { 1 });
        DisposeMetadata(result);
        Assert.AreEqual(2, handler.Calls.Count);
        Assert.AreEqual(uploadUrl, handler.Calls[1].Request.RequestUri!.AbsoluteUri);
    }

    private static async Task AssertLiveErrorAsync(InteractionsApiException error, FileHandler handler, HttpStatusCode status, string body)
    {
        Assert.AreSame(handler.Calls.Last().Request, error.Request);
        Assert.AreSame(handler.Responses.Last(), error.Response);
        Assert.AreEqual(status, error.Response.StatusCode);
        Assert.AreEqual((int)status, ((ApiException)error).StatusCode);
        Assert.AreEqual(body, error.Body);
        Assert.IsFalse(handler.Responses.Last().Disposed);
        Assert.AreEqual(body, await error.Response.Content.ReadAsStringAsync());
        var content = error.Request.Content;
        error.Request.Content = content;
    }

    private static Client CreateClient(FileHandler handler, bool retries = false) => new(
        enterprise: false,
        apiKey: "test-key",
        httpOptions: new HttpOptions
        {
            ApiVersion = "v1beta",
            BaseUrl = "https://example.test",
            RetryOptions = retries ? new HttpRetryOptions { Attempts = 3, InitialDelay = 0.01, MaxDelay = 0.01 } : null
        },
        clientOptions: new ClientOptions { HttpClientFactory = () => new HttpClient(handler, disposeHandler: false) });

    private static Google.GenAI.Interactions.GenAI CreateInteractionsClient(FileHandler handler, TimeSpan timeout) => new(
        security: new Google.GenAI.Interactions.Models.Components.Security { ApiKey = "test-key" },
        serverUrl: "https://example.test",
        client: new InteractionsHttpClient(new HttpClient(handler, disposeHandler: false)),
        timeout: timeout);

    private static RetryConfig FastRetryConfig() => new(
        strategy: RetryConfig.RetryStrategy.ATTEMPT_COUNT_BACKOFF,
        backoff: new BackoffStrategy(initialIntervalMs: 10L, maxIntervalMs: 10L, maxElapsedTimeMs: 1000L, exponent: 1),
        retryConnectionErrors: true,
        maxRetries: 2);

    private static TrackedResponse Start()
    {
        var response = new TrackedResponse(HttpStatusCode.OK);
        response.Headers.Add("X-Goog-Upload-URL", "https://example.test/upload/session");
        return response;
    }

    private static TrackedResponse Ok(string body) => new(HttpStatusCode.OK, new StringContent(body));

    private static void DisposeMetadata(UploadEnvironmentFileResponse response)
    {
        response.HttpMeta.Response.Dispose();
        response.HttpMeta.Request.Dispose();
    }

    private static void AssertExclusiveFileAccess(string path)
    {
        using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    private static void AssertRequestDisposed(HttpRequestMessage request) =>
        Assert.ThrowsException<ObjectDisposedException>(() => request.Content = null);

    private static T RequireType<T>(object value)
    {
        Assert.IsInstanceOfType<T>(value);
        return (T)value;
    }

    private static async Task<Exception> ReadFailureAsync(Task operation)
    {
        try
        {
            await operation.WaitAsync(Watchdog);
        }
        catch (Exception error)
        {
            return error;
        }
        throw new AssertFailedException("Expected the operation to fail.");
    }

    private static async Task AssertTimedOutAsync(Task operation) =>
        AssertTimeout(RequireType<TaskCanceledException>(await ReadFailureAsync(operation)));

    private static void AssertTimeout(TaskCanceledException error) =>
        Assert.IsInstanceOfType<TimeoutException>(error.InnerException);

    private static async Task AssertCancelledAsync(Task operation, CancellationToken token)
    {
        var error = RequireType<OperationCanceledException>(await ReadFailureAsync(operation));
        Assert.AreEqual(token, error.CancellationToken);
    }

    private static async Task DrainAsync(Task operation)
    {
        try
        {
            await operation.WaitAsync(Watchdog);
        }
        catch (Exception) when (operation.IsCompleted)
        {
        }
    }

    private sealed record Call(HttpRequestMessage Request, string Command, string Offset, byte[] Bytes);

    private sealed class FileHandler(
        Func<Call, TrackedResponse> send,
        Func<Call, bool>? stall = null,
        TimeSpan delay = default) : HttpMessageHandler
    {
        public List<Call> Calls { get; } = new();
        public List<TrackedResponse> Responses { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bytes = request.Content == null ? Array.Empty<byte>() : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            var call = new Call(request, Header(request, "X-Goog-Upload-Command"), Header(request, "X-Goog-Upload-Offset"), bytes);
            Calls.Add(call);
            if (stall?.Invoke(call) == true)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }
            var response = send(call);
            Responses.Add(response);
            return response;
        }

        private static string Header(HttpRequestMessage request, string name) =>
            request.Headers.TryGetValues(name, out var values) ? values.Single() : "";

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var response in Responses)
                {
                    if (!response.Disposed)
                    {
                        response.Dispose();
                    }
                }
                foreach (var call in Calls)
                {
                    call.Request.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }

    private sealed class TrackedResponse : HttpResponseMessage
    {
        public int DisposalCount { get; private set; }
        public bool Disposed => DisposalCount != 0;
        public Action? BeforeDispose { get; init; }
        public Exception? DisposeFailure { get; init; }

        public TrackedResponse(HttpStatusCode status, HttpContent? content = null) : base(status)
        {
            Content = content;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposalCount++;
                BeforeDispose?.Invoke();
            }
            base.Dispose(disposing);
            if (disposing && DisposeFailure != null)
            {
                throw DisposeFailure;
            }
        }
    }

    private sealed class ObservedContent() : ByteArrayContent(new byte[] { 1 })
    {
        public bool Disposed { get; private set; }
        public Exception? DisposeFailure { get; init; }

        protected override void Dispose(bool disposing)
        {
            bool firstDisposal = disposing && !Disposed;
            Disposed |= disposing;
            base.Dispose(disposing);
            if (firstDisposal && DisposeFailure != null)
            {
                throw DisposeFailure;
            }
        }
    }

    private sealed class RequestHook(Func<HttpRequestMessage, HttpRequestMessage> replace) : IBeforeRequestHook
    {
        public Task<HttpRequestMessage> BeforeRequestAsync(BeforeRequestContext context, HttpRequestMessage request) =>
            Task.FromResult(replace(request));
    }

    private class ObservedStream(byte[] bytes, bool seekable = true, int maxRead = int.MaxValue) : MemoryStream(bytes)
    {
        public override bool CanSeek => seekable && base.CanSeek;
        public bool Disposed { get; private set; }
        public int BufferLength { get; private set; }
        public TaskCompletionSource<bool> Disposal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token)
        {
            BufferLength = buffer.Length;
            return base.ReadAsync(buffer, offset, Math.Min(count, maxRead), token);
        }

        protected override void Dispose(bool disposing)
        {
            Disposed |= disposing;
            if (disposing)
            {
                Disposal.TrySetResult(true);
            }
            base.Dispose(disposing);
        }
    }

    private sealed class CopyStream(byte[] bytes, string outcome) : ObservedStream(bytes)
    {
        public TaskCompletionSource<bool> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken CopyToken { get; private set; }
        public IOException Failure { get; } = new("Copy failed.");

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken token)
        {
            CopyToken = token;
            Entered.TrySetResult(true);
            if (outcome == "exception")
            {
                throw Failure;
            }
            if (outcome == "cancellation")
            {
                await Release.Task.WaitAsync(token);
            }
            await base.CopyToAsync(destination, bufferSize, token);
        }
    }

    private sealed class StalledStream : Stream
    {
        public bool Disposed { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new AssertFailedException("A synchronous read reached the stalled body.");

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token);
            return 0;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            await Task.Delay(Timeout.Infinite, token);
            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            Disposed |= disposing;
            base.Dispose(disposing);
        }
    }

    private sealed class PendingAcquisitionContent : HttpContent
    {
        public TaskCompletionSource<bool> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Stream> Acquisition { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            CreateContentReadStreamAsync(CancellationToken.None);

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken token)
        {
            Entered.TrySetResult(true);
            return token.CanBeCanceled ? Acquisition.Task.WaitAsync(token) : Acquisition.Task;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new NotSupportedException();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class PendingContent(bool releaseOnDispose = true) : HttpContent
    {
        public TaskCompletionSource<bool> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Stream> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken ReadToken { get; private set; }
        public bool Disposed { get; private set; }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            await WaitForReadAsync(CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token) =>
            await WaitForReadAsync(token);

        protected override Task<Stream> CreateContentReadStreamAsync() => WaitForReadAsync(CancellationToken.None);

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken token) => WaitForReadAsync(token);

        private async Task<Stream> WaitForReadAsync(CancellationToken token)
        {
            ReadToken = token;
            Entered.TrySetResult(true);
            try
            {
                return await Release.Task.WaitAsync(token);
            }
            finally
            {
                Finished.TrySetResult(true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Disposed |= disposing;
            if (disposing && releaseOnDispose && Entered.Task.IsCompleted)
            {
                Release.TrySetException(new IOException("Content closed during read."));
            }
            base.Dispose(disposing);
        }
    }
}
