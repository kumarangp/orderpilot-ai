using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;

namespace OrderPilot.Api.Ai;

// Fixes a Gemini 3 quirk when it's used through the OpenAI-compatible endpoint.
//
// Problem: when Gemini asks for a tool, each tool call carries a "thought signature":
//   tool_calls[i].extra_content.google.thought_signature
// Gemini REQUIRES that signature to be sent back with the tool call on the next request
// (the one that carries the tool result). The OpenAI .NET library doesn't know this
// Gemini-only field and drops it, so Gemini answers 400 "Function call is missing a thought_signature".
//
// Fix: an HttpClient DelegatingHandler (HTTP middleware) between the OpenAI library and Gemini:
//   - RESPONSES: reads the stream as it passes through and remembers signature by tool-call id
//   - REQUESTS : puts the remembered signature back onto matching tool calls
// If a signature is unknown, it uses Gemini's documented placeholder value as a last resort.
public sealed class GeminiThoughtSignatureHandler(IMemoryCache cache, ILogger<GeminiThoughtSignatureHandler> logger)
    : DelegatingHandler(new SocketsHttpHandler())
{
    private const string Placeholder = "skip_thought_signature_validator";
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(30);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // ---- outgoing: restore signatures ----
        if (request.Method == HttpMethod.Post && request.Content is not null)
        {
            var body = await request.Content.ReadAsStringAsync(ct);
            var patched = RestoreSignatures(body);
            if (patched is not null)
            {
                var contentType = request.Content.Headers.ContentType;
                request.Content = new StringContent(patched, Encoding.UTF8);
                if (contentType is not null) request.Content.Headers.ContentType = contentType;
            }
        }

        var response = await base.SendAsync(request, ct);

        // ---- incoming: remember signatures, without breaking streaming ----
        if (response.IsSuccessStatusCode)
        {
            var inner = await response.Content.ReadAsStreamAsync(ct);
            var wrapped = new StreamContent(new SignatureCaptureStream(inner, Remember));
            foreach (var h in response.Content.Headers) wrapped.Headers.TryAddWithoutValidation(h.Key, h.Value);
            response.Content = wrapped;
        }
        return response;
    }

    private void Remember(string toolCallId, string signature) =>
        cache.Set($"gemini-sig:{toolCallId}", signature, Keep);

    private string? RestoreSignatures(string body)
    {
        if (!body.Contains("\"tool_calls\"")) return null;
        JsonNode? root;
        try { root = JsonNode.Parse(body); } catch { return null; }
        if (root?["messages"] is not JsonArray messages) return null;

        var changed = false;
        foreach (var msg in messages)
        {
            if (msg?["tool_calls"] is not JsonArray calls) continue;
            for (var i = 0; i < calls.Count; i++)
            {
                if (calls[i] is not JsonObject call || call["extra_content"] is not null) continue;
                var id = call["id"]?.GetValue<string>();
                var sig = id is null ? null : cache.Get<string>($"gemini-sig:{id}");
                if (sig is null && i == 0)
                {
                    sig = Placeholder;    // the first call of each step must carry one
                    logger.LogDebug("No stored thought signature for tool call {Id}; using placeholder", id);
                }
                if (sig is null) continue;
                call["extra_content"] = new JsonObject { ["google"] = new JsonObject { ["thought_signature"] = sig } };
                changed = true;
            }
        }
        return changed ? root.ToJsonString() : null;
    }

    // Pass-through stream: hands every byte to the OpenAI library unchanged (so streaming still
    // works) and, on the side, parses each JSON event looking for tool calls with signatures.
    private sealed class SignatureCaptureStream(Stream inner, Action<string, string> remember) : Stream
    {
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
        private readonly StringBuilder _text = new();
        private readonly Dictionary<int, string> _idsByIndex = [];   // streaming sends the id once, by index
        private bool _sawSse;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            var n = await inner.ReadAsync(buffer, ct);
            Inspect(buffer.Span[..n], n == 0);
            return n;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = inner.Read(buffer, offset, count);
            Inspect(buffer.AsSpan(offset, n), n == 0);
            return n;
        }

        private void Inspect(ReadOnlySpan<byte> bytes, bool end)
        {
            try
            {
                var chars = new char[_decoder.GetCharCount(bytes, flush: end)];
                _decoder.GetChars(bytes, chars, flush: end);
                _text.Append(chars);

                // Server-sent events: one "data: {json}" per line
                int nl;
                while ((nl = IndexOf(_text, '\n')) >= 0)
                {
                    var line = _text.ToString(0, nl).TrimEnd('\r');
                    _text.Remove(0, nl + 1);
                    if (line.StartsWith("data: ") && line != "data: [DONE]")
                    {
                        _sawSse = true;
                        Scan(line[6..]);
                    }
                }
                // Non-streaming response: the whole body is one JSON document
                if (end && !_sawSse && _text.Length > 0) Scan(_text.ToString());
            }
            catch
            {
                // Never let signature capture break the actual response.
            }
        }

        private void Scan(string json)
        {
            if (!json.Contains("tool_calls")) return;
            if (JsonNode.Parse(json)?["choices"] is not JsonArray choices) return;
            foreach (var choice in choices)
            {
                var calls = (choice?["delta"]?["tool_calls"] ?? choice?["message"]?["tool_calls"]) as JsonArray;
                if (calls is null) continue;
                for (var i = 0; i < calls.Count; i++)
                {
                    var call = calls[i];
                    var index = call?["index"]?.GetValue<int>() ?? i;
                    var id = call?["id"]?.GetValue<string>();
                    if (!string.IsNullOrEmpty(id)) _idsByIndex[index] = id;
                    else _idsByIndex.TryGetValue(index, out id);

                    var sig = call?["extra_content"]?["google"]?["thought_signature"]?.GetValue<string>();
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(sig)) remember(id, sig);
                }
            }
        }

        private static int IndexOf(StringBuilder sb, char c)
        {
            for (var i = 0; i < sb.Length; i++) if (sb[i] == c) return i;
            return -1;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
