using System.Runtime.CompilerServices;
using LocalLLMLab.Application.Connectivity;

namespace LocalLLMLab.Infrastructure.Connectivity;

internal sealed partial class ProtectedLocalSession
{
    public async IAsyncEnumerable<string> StreamAsync(LocalRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Uri address = ValidateRequest(request);
        // The inference adapter needs only this assessed native streaming route.
        if (address.AbsolutePath != "/completion" || request.Method != LocalRequestMethod.Post)
            throw new EndpointSecurityException("stream-unexpected-route");
        CancellationTokenSource cancellation;
        string key;
        lock (_gate)
        {
            if (_dispose is not null) throw new EndpointSecurityException("session-closed");
            cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            cancellation.CancelAfter(_timeout); key = _credential.Value; _active++;
        }
        async Task<T> Guard<T>(Func<Task<T>> action)
        {
            try { return await action().ConfigureAwait(false); }
            catch (Exception error) { throw Sanitise(error, cancellationToken, cancellation); }
        }
        int completed = 0;
        void CompleteOnce() { if (Interlocked.Exchange(ref completed, 1) == 0) CompleteRequest(); }
        using (cancellation)
        try
        {
            using var message = CreateMessage(request, address, key);
            using var response = await Guard(() => OpenResponseAsync(message, cancellation.Token)).ConfigureAwait(false);
            // A consumer can be suspended at yield. Cancellation must close the HTTP response and
            // release transport ownership without requiring another MoveNext/Dispose from that consumer.
            using var cancelledResponse = cancellation.Token.Register(() =>
            {
                try { response.Dispose(); }
                finally { CompleteOnce(); }
            });
            if ((int)response.StatusCode != 200 || response.Content.Headers.ContentType?.MediaType != "text/event-stream")
                throw new EndpointSecurityException("stream-response-type");
            using var stream = await Guard(() => response.Content.ReadAsStreamAsync(cancellation.Token)).ConfigureAwait(false);
            await using var events = BoundedSseReader.ReadAsync(stream, _maximumBytes, key, cancellation.Token).GetAsyncEnumerator();
            while (await Guard(() => events.MoveNextAsync().AsTask()).ConfigureAwait(false))
            {
                if (cancellation.IsCancellationRequested)
                    throw Sanitise(new OperationCanceledException(), cancellationToken, cancellation);
                yield return events.Current;
            }
        }
        finally { CompleteOnce(); }
    }
}
