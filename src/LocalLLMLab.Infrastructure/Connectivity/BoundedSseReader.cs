using System.Runtime.CompilerServices;
using System.Text;
using LocalLLMLab.Application.Connectivity;

namespace LocalLLMLab.Infrastructure.Connectivity;

// Assessed data-only SSE framing. Limits apply to raw bytes, including comments and delimiters.
internal static class BoundedSseReader
{
    internal const int MaximumEventBytes = 64 * 1024;
    internal static async IAsyncEnumerable<string> ReadAsync(Stream stream, int maximumBytes, string credential,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        byte[] block = new byte[4096];
        using var line = new MemoryStream();
        var data = new StringBuilder();
        var utf8 = new UTF8Encoding(false, true);
        long total = 0;
        int eventBytes = 0;
        bool hasData = false;
        while (true)
        {
            int count = await stream.ReadAsync(block, cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                if (line.Length != 0 || hasData) throw new EndpointSecurityException("stream-truncated-event");
                yield break;
            }
            total += count;
            if (total > maximumBytes) throw new EndpointSecurityException("response-too-large");
            for (int i = 0; i < count; i++)
            {
                if (++eventBytes > MaximumEventBytes) throw new EndpointSecurityException("stream-event-too-large");
                byte value = block[i];
                if (value != '\n') { line.WriteByte(value); continue; }
                int length = (int)line.Length;
                if (length > 0 && line.GetBuffer()[length - 1] == '\r') length--;
                string text;
                try { text = utf8.GetString(line.GetBuffer(), 0, length); }
                catch (DecoderFallbackException) { throw new EndpointSecurityException("stream-invalid-utf8"); }
                line.SetLength(0);
                if (text.Length == 0)
                {
                    if (hasData)
                    {
                        string payload = data.ToString();
                        if (payload.Contains(credential, StringComparison.Ordinal)) throw new EndpointSecurityException("credential-in-response");
                        yield return payload;
                    }
                    data.Clear(); hasData = false; eventBytes = 0;
                }
                else if (text.StartsWith(':')) { }
                else if (text.StartsWith("data:", StringComparison.Ordinal))
                {
                    if (hasData) data.Append('\n');
                    data.Append(text.AsSpan(text.Length > 5 && text[5] == ' ' ? 6 : 5));
                    hasData = true;
                }
                else throw new EndpointSecurityException("stream-unexpected-field");
            }
        }
    }
}
