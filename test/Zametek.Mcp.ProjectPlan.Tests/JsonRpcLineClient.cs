using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Zametek.Mcp.ProjectPlan.Tests
{
    // An MCP client as an agent is one on the wire: JSON-RPC messages, one to a line. The SDK has no client over a plain
    // stream, and this also holds the framing that zpp mcp passes on byte for byte.
    internal sealed class JsonRpcLineClient
        : IAsyncDisposable
    {
        private static readonly TimeSpan s_AnswerLimit = TimeSpan.FromSeconds(30);

        private readonly Stream m_Stream;
        private readonly StreamReader m_Reader;
        private int m_NextId;

        public JsonRpcLineClient(Stream stream)
        {
            m_Stream = stream;
            m_Reader = new StreamReader(stream, new UTF8Encoding(false));
        }

        // The handshake of MCP: initialize, and then the notification that the client is ready.
        public async Task<JsonElement> InitializeAsync()
        {
            JsonElement result = await RequestAsync(@"initialize", new JsonObject
            {
                [@"protocolVersion"] = @"2025-06-18",
                [@"capabilities"] = new JsonObject(),
                [@"clientInfo"] = new JsonObject { [@"name"] = @"test", [@"version"] = @"1.0" },
            });

            await SendAsync(new JsonObject { [@"jsonrpc"] = @"2.0", [@"method"] = @"notifications/initialized" });
            return result;
        }

        // The text of a tool's answer, read as JSON, or the error that the tool gave.
        public async Task<(JsonElement Answer, bool IsError)> CallToolAsync(string name, JsonObject? arguments = null)
        {
            JsonElement result = await RequestAsync(@"tools/call", new JsonObject
            {
                [@"name"] = name,
                [@"arguments"] = arguments ?? [],
            });

            bool isError = result.TryGetProperty(@"isError", out JsonElement error) && error.GetBoolean();
            string text = result.GetProperty(@"content")[0].GetProperty(@"text").GetString() ?? string.Empty;
            return (isError ? JsonSerializer.SerializeToElement(text) : JsonDocument.Parse(text).RootElement, isError);
        }

        // The result of a request; a JSON-RPC error fails the test.
        public async Task<JsonElement> RequestAsync(string method, JsonNode? parameters = null)
        {
            int id = ++m_NextId;
            await SendAsync(new JsonObject
            {
                [@"jsonrpc"] = @"2.0",
                [@"id"] = id,
                [@"method"] = method,
                [@"params"] = parameters ?? new JsonObject(),
            });

            using var limit = new CancellationTokenSource(s_AnswerLimit);

            while (true)
            {
                string line = await m_Reader.ReadLineAsync(limit.Token)
                    ?? throw new EndOfStreamException($@"The server closed the connection before it answered {method}.");

                using JsonDocument message = JsonDocument.Parse(line);
                JsonElement root = message.RootElement;

                // Notifications and logs of the server come between the answers.
                if (!root.TryGetProperty(@"id", out JsonElement answerId)
                    || answerId.ValueKind != JsonValueKind.Number
                    || answerId.GetInt32() != id)
                {
                    continue;
                }

                if (root.TryGetProperty(@"error", out JsonElement error))
                {
                    throw new InvalidOperationException($@"{method} failed: {error}");
                }

                return root.GetProperty(@"result").Clone();
            }
        }

        private async Task SendAsync(JsonNode message)
        {
            byte[] line = Encoding.UTF8.GetBytes(message.ToJsonString() + "\n");
            await m_Stream.WriteAsync(line);
            await m_Stream.FlushAsync();
        }

        public async ValueTask DisposeAsync()
        {
            m_Reader.Dispose();
            await m_Stream.DisposeAsync();
        }
    }
}
