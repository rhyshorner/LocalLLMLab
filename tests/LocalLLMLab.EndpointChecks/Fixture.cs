using System.Net;
using System.Net.Sockets;
using System.Text;

namespace LocalLLMLab.EndpointChecks;

// Small bounded HTTP/1.1 fixture with actual process-owned TCP sockets, not HTTP.sys.
internal static class Fixture
{
    internal static async Task<int> Run(string[] args)
    {
        string mode = args[1];
        string Flag(string flag) => args[Array.IndexOf(args, flag) + 1];
        if (Flag("--host") != "127.0.0.1") return 2;
        if (mode == "exit") return 3;
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        if (mode == "idle") { await Task.Delay(TimeSpan.FromSeconds(12)); return 0; }
        string key = File.ReadAllText(Flag("--api-key-file")).Trim();
        var listener = new TcpListener(IPAddress.Loopback, int.Parse(Flag("--port"))) { ExclusiveAddressUse = true };
        listener.Start();
        var requests = new List<Task>();
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(lifetime.Token);
                requests.Add(Respond(client, mode, key, args, lifetime.Token));
            }
        }
        catch (OperationCanceledException) { }
        finally { listener.Stop(); await Task.WhenAll(requests); }
        return 0;
    }

    private static async Task Respond(TcpClient client, string mode, string key, string[] args, CancellationToken token)
    {
        using (client)
        try
        {
            var stream = client.GetStream();
            byte[] one = new byte[1]; using var header = new MemoryStream();
            while (header.Length < 16384)
            {
                int got = await stream.ReadAsync(one, token); if (got == 0) return;
                header.WriteByte(one[0]);
                if (header.Length >= 4 && Encoding.ASCII.GetString(header.GetBuffer(), (int)header.Length - 4, 4) == "\r\n\r\n") break;
            }
            string[] lines = Encoding.ASCII.GetString(header.ToArray()).Split("\r\n");
            int remaining = 0;
            string? length = lines.FirstOrDefault(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
            if (length is not null && (!int.TryParse(length.Split(':', 2)[1].Trim(), out remaining) || remaining is < 0 or > 65536)) return;
            byte[] discard = new byte[4096];
            while (remaining > 0)
            {
                int got = await stream.ReadAsync(discard.AsMemory(0, Math.Min(discard.Length, remaining)), token);
                if (got == 0) return;
                remaining -= got;
            }
            string[] first = lines[0].Split(' '); string method = first[0]; string path = first[1].Split('?')[0];
            bool authenticated = lines.Any(line => line.Equals("Authorization: Bearer " + key, StringComparison.Ordinal));
            if (authenticated && path == "/completion" && mode.StartsWith("stream-", StringComparison.Ordinal))
            {
                string type = mode == "stream-type" ? "application/json" : "text/event-stream";
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: {type}\r\nConnection: close\r\n\r\n"), token);
                string text = mode switch
                {
                    "stream-secret" => "data: " + key + "\n\n",
                    "stream-truncated" => "data: {}\n",
                    "stream-event-limit" => "data: " + new string('x', 65536) + "\n\n",
                    "stream-total-limit" => string.Concat(Enumerable.Repeat(": comment\n\n", 100)),
                    _ => "data: {\"content\":\"é😀\",\"stop\":false}\r\n\r\n"
                };
                // Deliberately split UTF-8 and SSE delimiters across individual writes.
                foreach (byte value in Encoding.UTF8.GetBytes(text)) await stream.WriteAsync(new byte[] { value }, token);
                if (mode == "stream-wait") await Task.Delay(TimeSpan.FromSeconds(10), token);
                return;
            }
            int status = 200; string body = "{\"protected\":true}"; string extra = "";
            if (path is "/health" or "/v1/health")
            {
                if (method != "GET") { status = 404; body = "{}"; }
                else if (mode == "bad-health") body = "{\"status\":\"ok\",\"model_path\":\"private-synthetic-path\"}";
                else if (mode == "never-ready") { status = 503; body = "{\"error\":{\"code\":503,\"message\":\"Loading model\",\"type\":\"unavailable_error\"}}"; }
                else body = "{\"status\":\"ok\"}";
            }
            else if (!authenticated) { status = 401; body = "{\"error\":\"unauthorised\"}"; }
            else if (path == "/redirect")
            {
                status = 302; body = "{}";
                string port = args[Array.IndexOf(args, "--target-port") + 1];
                extra = "Location: http://127.0.0.1:" + port + "/capture\r\n";
            }
            else if (path == "/slow") await Task.Delay(TimeSpan.FromSeconds(2), token);
            else if (path == "/error-echo") { status = 401; body = key; }
            byte[] content = Encoding.UTF8.GetBytes(body);
            byte[] headers = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Result\r\nContent-Type: application/json\r\nContent-Length: {content.Length}\r\nConnection: close\r\n{extra}\r\n");
            await stream.WriteAsync(headers, token); await stream.WriteAsync(content, token);
        }
        catch (IOException) { }
        catch (OperationCanceledException) { }
    }
}
