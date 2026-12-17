using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Connectivity;

/// <summary>Approval-gated HTTPS GET transfer only. No credentials, automatic redirects,
/// update scheduling, model acquisition decisions or filesystem ownership.</summary>
public sealed class ApprovedExternalTransfer : IDisposable
{
    private readonly ConnectivityPolicy _policy;
    private readonly HttpClient _client;
    public ApprovedExternalTransfer(ConnectivityPolicy policy) : this(policy,
        new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false }) { }
    internal ApprovedExternalTransfer(ConnectivityPolicy policy, HttpMessageHandler handler)
    { _policy = policy; _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan }; }

    public async Task<long> CopyAsync(ExternalRequestApproval approval, Stream destination, long maximumBytes,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (maximumBytes <= 0 || !destination.CanWrite) throw new ConnectivityException("invalid-transfer");
        WindowsProcessLauncher.ValidateTimeout(timeout, false);
        using var lease = _policy.BeginExternalRequest(approval, cancellationToken);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lease.CancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, lease.Destination);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            if ((int)response.StatusCode is >= 300 and < 400) throw new ConnectivityException("redirect-blocked");
            if (!response.IsSuccessStatusCode) throw new ConnectivityException("external-status");
            if (response.Content.Headers.ContentLength > maximumBytes) throw new ConnectivityException("transfer-too-large");
            using var source = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            byte[] block = new byte[16384]; long total = 0; int read;
            while ((read = await source.ReadAsync(block, deadline.Token).ConfigureAwait(false)) != 0)
            {
                if (read > maximumBytes - total) throw new ConnectivityException("transfer-too-large");
                await destination.WriteAsync(block.AsMemory(0, read), deadline.Token).ConfigureAwait(false); total += read;
            }
            return total;
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
            throw new ConnectivityException(lease.CancellationToken.IsCancellationRequested ? "offline-or-revoked" : "transfer-timeout");
        }
        catch (ConnectivityException) { throw; }
        catch { throw new ConnectivityException("external-transport"); }
    }
    public void Dispose() => _client.Dispose();
}
