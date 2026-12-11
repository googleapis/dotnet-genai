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
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI.Interactions.Utils.Retries;
using Task = System.Threading.Tasks.Task;

namespace Google.GenAI.Tests
{
  /// <summary>
  /// Test helpers for Interactions automatic continuation: the continuation token encoding, a
  /// fake server that plays back scripted hops (unary responses, SSE events and HTTP errors) and
  /// records what each request sent, and a client wired to it.
  /// </summary>
  /// <remarks>
  /// Kept apart from the conformance runner, which needs the shared cross-language spec file and
  /// isn't published, so that <see cref="InteractionsContinuationTest"/> builds without it.
  /// </remarks>
  internal static class InteractionsContinuationTestSupport
  {
    internal static Client MakeClient(HttpMessageHandler server) =>
        new Client(apiKey: "test-key",
                   clientOptions: new Types.ClientOptions { HttpClientFactory = () => new HttpClient(server) });

    /// <summary>
    /// Retries are the continuation loop's job in these cases, so the SDK's own retries (which would
    /// send extra requests the cases do not script) are disabled per call.
    /// </summary>
    internal static readonly RetryConfig NoRetries = new RetryConfig(RetryConfig.RetryStrategy.NONE);

    #region Wire format

    internal static string EncodeToken(string name) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(name));

    internal static string? DecodeToken(string? value)
    {
      if (value == null)
      {
        return null;
      }
      string b64 = value.Replace('-', '+').Replace('_', '/');
      b64 += new string('=', (4 - b64.Length % 4) % 4);
      return Encoding.UTF8.GetString(Convert.FromBase64String(b64));
    }

    private static JsonObject WireStep(JsonElement step)
    {
      if (step.TryGetProperty("text", out JsonElement text))
      {
        return new JsonObject
        {
          ["type"] = "model_output",
          ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text.GetString() }),
        };
      }
      if (step.TryGetProperty("user_input", out JsonElement userInput))
      {
        return new JsonObject
        {
          ["type"] = "user_input",
          ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = userInput.GetString() }),
        };
      }
      if (step.TryGetProperty("thought", out JsonElement thought))
      {
        return new JsonObject { ["type"] = "thought", ["signature"] = thought.GetString() };
      }
      if (step.TryGetProperty("function_call", out JsonElement functionCall))
      {
        string name = functionCall.GetString()!;
        return new JsonObject
        {
          ["type"] = "function_call",
          ["id"] = $"call_{name}",
          ["name"] = name,
          ["arguments"] = new JsonObject(),
        };
      }
      throw new NotSupportedException($"Unknown step: {step}");
    }

    /// <summary>Converts a case interaction to the API's JSON wire format.</summary>
    internal static JsonObject WireInteraction(JsonElement r)
    {
      var payload = new JsonObject();
      if (r.TryGetProperty("id", out JsonElement id))
      {
        payload["id"] = id.GetString();
      }
      if (r.TryGetProperty("status", out JsonElement status))
      {
        payload["status"] = status.GetString();
      }
      if (r.TryGetProperty("token", out JsonElement token))
      {
        payload["continuation_token"] = EncodeToken(token.GetString()!);
      }
      if (r.TryGetProperty("previous_interaction_id", out JsonElement previousId))
      {
        payload["previous_interaction_id"] = previousId.GetString();
      }
      if (r.TryGetProperty("continuation_ids", out JsonElement continuationIds))
      {
        payload["continuation_ids"] = new JsonArray(
            continuationIds.EnumerateArray().Select(e => (JsonNode?)e.GetString()).ToArray());
      }
      if (r.TryGetProperty("steps", out JsonElement steps))
      {
        payload["steps"] = new JsonArray(steps.EnumerateArray().Select(s => (JsonNode?)WireStep(s)).ToArray());
      }
      else if (r.TryGetProperty("text", out JsonElement text))
      {
        payload["steps"] = new JsonArray(new JsonObject
        {
          ["type"] = "model_output",
          ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text.GetString() }),
        });
      }
      if (r.TryGetProperty("usage", out JsonElement usage))
      {
        var names = new Dictionary<string, string>
        {
          ["input"] = "total_input_tokens",
          ["output"] = "total_output_tokens",
          ["total"] = "total_tokens",
        };
        var usageJson = new JsonObject();
        foreach (JsonProperty p in usage.EnumerateObject())
        {
          usageJson[names[p.Name]] = p.Value.GetInt32();
        }
        payload["usage"] = usageJson;
      }
      return payload;
    }

    /// <summary>
    /// Converts a case event to the API's SSE event JSON. <paramref name="hopId"/> is the id of
    /// the hop's interaction so far (from its interaction.created event), or "" if none was sent.
    /// </summary>
    private static JsonObject WireEvent(JsonElement e, string hopId)
    {
      if (e.TryGetProperty("created", out JsonElement created))
      {
        return new JsonObject
        {
          ["event_type"] = "interaction.created",
          ["interaction"] = new JsonObject { ["id"] = created.GetString(), ["status"] = "in_progress" },
        };
      }
      if (e.TryGetProperty("text", out JsonElement text))
      {
        return new JsonObject
        {
          ["event_type"] = "step.delta",
          ["index"] = 0,
          ["delta"] = new JsonObject { ["type"] = "text", ["text"] = text.GetString() },
        };
      }
      if (e.TryGetProperty("checkpoint", out JsonElement checkpoint))
      {
        return new JsonObject
        {
          ["event_type"] = "interaction.status_update",
          ["interaction_id"] = hopId,
          ["status"] = "in_progress",
          ["continuation_token"] = EncodeToken(checkpoint.GetString()!),
        };
      }
      if (e.TryGetProperty("completed", out JsonElement completed))
      {
        return new JsonObject
        {
          ["event_type"] = "interaction.completed",
          ["interaction"] = WireInteraction(completed),
        };
      }
      if (e.TryGetProperty("error", out JsonElement error))
      {
        return new JsonObject
        {
          ["event_type"] = "error",
          ["error"] = new JsonObject { ["code"] = error.GetInt32().ToString(), ["message"] = "conformance" },
        };
      }
      throw new NotSupportedException($"Unknown event: {e}");
    }

    private static string ErrorBody(int code) =>
        new JsonObject
        {
          ["error"] = new JsonObject
          {
            ["code"] = code,
            ["message"] = "conformance",
            ["status"] = "ERROR",
          },
        }.ToJsonString();

    #endregion

    #region Fake server

    /// <summary>Answers each HTTP request with the next scripted hop.</summary>
    internal sealed class FakeServer : HttpMessageHandler
    {
      private readonly List<JsonElement> _hops;

      public FakeServer(JsonElement hops)
      {
        _hops = hops.EnumerateArray().ToList();
      }

      public FakeServer(string hopsJson) : this(JsonDocument.Parse(hopsJson).RootElement.Clone())
      {
      }

      public List<string?> RequestTokens { get; } = new();
      public List<string?> RequestPreviousIds { get; } = new();
      public List<bool> RequestInputs { get; } = new();
      public List<int?> RequestMaxOutputTokens { get; } = new();
      public List<JsonNode?> RequestGenerationConfigs { get; } = new();

      /// <summary>Test hook run before each request is answered (1-based request number).</summary>
      public Func<int, CancellationToken, Task>? OnRequest { get; set; }

      /// <summary>Test hook run before each SSE event of a stream is sent (request number, event index).</summary>
      public Action<int, int>? BeforeEvent { get; set; }

      protected override async Task<HttpResponseMessage> SendAsync(
          HttpRequestMessage request, CancellationToken cancellationToken)
      {
        string body = request.Content == null ? "{}" : await request.Content.ReadAsStringAsync();
        JsonNode requestJson = JsonNode.Parse(body)!;
        RequestTokens.Add(DecodeToken(requestJson["continuation_token"]?.GetValue<string>()));
        RequestPreviousIds.Add(requestJson["previous_interaction_id"]?.GetValue<string>());
        RequestInputs.Add(requestJson.AsObject().ContainsKey("input"));
        JsonNode? generationConfig = requestJson["generation_config"];
        RequestGenerationConfigs.Add(generationConfig?.DeepClone());
        RequestMaxOutputTokens.Add(generationConfig?["max_output_tokens"]?.GetValue<int>());
        if (RequestTokens.Count > _hops.Count)
        {
          throw new InvalidOperationException(
              $"Unexpected request #{RequestTokens.Count}; the case scripts {_hops.Count}.");
        }
        JsonElement hop = _hops[RequestTokens.Count - 1];
        int requestNumber = RequestTokens.Count;
        if (OnRequest != null)
        {
          await OnRequest(requestNumber, cancellationToken);
        }

        if (hop.TryGetProperty("status", out JsonElement status))
        {
          return new HttpResponseMessage((HttpStatusCode)status.GetInt32())
          {
            Content = new StringContent(ErrorBody(status.GetInt32()), Encoding.UTF8,
                                        "application/json"),
          };
        }
        if (hop.TryGetProperty("transport_error", out JsonElement te) && te.GetBoolean())
        {
          // What SocketsHttpHandler raises when the connection is reset during a request.
          throw new HttpRequestException(
              "An error occurred while sending the request.",
              new IOException("Connection reset by peer"));
        }
        if (hop.TryGetProperty("response", out JsonElement response))
        {
          return new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(WireInteraction(response).ToJsonString(), Encoding.UTF8,
                                        "application/json"),
          };
        }

        // Streaming: one SSE event per chunk, then a clean end of stream ([DONE] sentinel)
        // or a dropped connection.
        var events = new List<byte[]>();
        string hopId = "";
        foreach (JsonElement e in hop.GetProperty("events").EnumerateArray())
        {
          if (e.TryGetProperty("created", out JsonElement created))
          {
            hopId = created.GetString()!;
          }
          JsonObject wire = WireEvent(e, hopId);
          events.Add(Encoding.UTF8.GetBytes(
              $"event: {wire["event_type"]!.GetValue<string>()}\ndata: {wire.ToJsonString()}\n\n"));
        }
        string? thenValue = hop.TryGetProperty("then", out JsonElement then) ? then.GetString() : null;
        bool drop = thenValue == "drop";
        bool omitSentinel = thenValue == "eof_without_sentinel";
        if (!drop && !omitSentinel)
        {
          byte[] done = Encoding.UTF8.GetBytes("data: [DONE]\n\n");
          if (events.Count > 0)
          {
            events[^1] = events[^1].Concat(done).ToArray();
          }
          else
          {
            events.Add(done);
          }
        }
        Action<int>? beforeEvent = BeforeEvent == null ? null : i => BeforeEvent(requestNumber, i);
        var content = new StreamContent(new ScriptedStream(events, drop, beforeEvent));
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            "text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
      }
    }

    /// <summary>
    /// A response body that returns one SSE event per read, then ends or fails like a dropped
    /// connection.
    /// </summary>
    private sealed class ScriptedStream : Stream
    {
      private readonly Queue<byte[]> _events;
      private readonly bool _drop;
      private readonly Action<int>? _beforeEvent;
      private byte[]? _current;
      private int _offset;
      private int _sent;

      public ScriptedStream(IEnumerable<byte[]> events, bool drop, Action<int>? beforeEvent = null)
      {
        _events = new Queue<byte[]>(events);
        _drop = drop;
        _beforeEvent = beforeEvent;
      }

      public override int Read(byte[] buffer, int offset, int count)
      {
        if (_current == null || _offset >= _current.Length)
        {
          if (_events.Count == 0)
          {
            if (_drop)
            {
              // What SocketsHttpHandler raises when the connection drops mid-body.
              throw new HttpIOException(HttpRequestError.ResponseEnded,
                                        "The response ended prematurely.");
            }
            return 0;
          }
          _beforeEvent?.Invoke(_sent++);
          _current = _events.Dequeue();
          _offset = 0;
        }
        int n = Math.Min(count, _current.Length - _offset);
        Array.Copy(_current, _offset, buffer, offset, n);
        _offset += n;
        return n;
      }

      public override Task<int> ReadAsync(byte[] buffer, int offset, int count,
                                          CancellationToken cancellationToken)
      {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Read(buffer, offset, count));
      }

      public override ValueTask<int> ReadAsync(Memory<byte> buffer,
                                               CancellationToken cancellationToken = default)
      {
        cancellationToken.ThrowIfCancellationRequested();
        byte[] tmp = new byte[buffer.Length];
        int n = Read(tmp, 0, tmp.Length);
        tmp.AsSpan(0, n).CopyTo(buffer.Span);
        return new ValueTask<int>(n);
      }

      public override bool CanRead => true;
      public override bool CanSeek => false;
      public override bool CanWrite => false;
      public override long Length => throw new NotSupportedException();
      public override long Position
      {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
      }
      public override void Flush() { }
      public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
      public override void SetLength(long value) => throw new NotSupportedException();
      public override void Write(byte[] buffer, int offset, int count) =>
          throw new NotSupportedException();
    }

    #endregion
  }
}
