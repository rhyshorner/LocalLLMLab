namespace LocalLLMLab.Application.Connectivity;

public enum ExternalRequestPurpose { ArtifactAcquisition, ManualUpdateCheck }

public sealed class ExternalRequestApproval
{
    internal Guid Issuer { get; }
    internal long Generation { get; }
    public Uri Destination { get; }
    public ExternalRequestPurpose Purpose { get; }
    internal ExternalRequestApproval(Guid issuer, long generation, Uri destination, ExternalRequestPurpose purpose)
    { Issuer = issuer; Generation = generation; Destination = destination; Purpose = purpose; }
    public override string ToString() => $"Explicit external approval ({Purpose}).";
}

public sealed class ExternalRequestLease : IDisposable
{
    private readonly CancellationTokenSource _cancellation;
    public Uri Destination { get; }
    public CancellationToken CancellationToken => _cancellation.Token;
    internal ExternalRequestLease(Uri destination, CancellationTokenSource cancellation)
    { Destination = destination; _cancellation = cancellation; }
    public void Dispose() => _cancellation.Dispose();
}

/// <summary>Application request policy, not OS network isolation. Approval must originate
/// from an explicit owner action in the eventual acquisition/update workflow.</summary>
public sealed class ConnectivityPolicy : IDisposable
{
    private readonly object _gate = new();
    private readonly Guid _issuer = Guid.NewGuid();
    private CancellationTokenSource _requests = new();
    private bool _offline, _disposed;
    private long _generation;
    public bool IsOffline { get { lock (_gate) return _offline; } }

    public ExternalRequestApproval ApproveExternalRequest(Uri destination, ExternalRequestPurpose purpose)
    {
        if (destination is null || !destination.IsAbsoluteUri || destination.Scheme != Uri.UriSchemeHttps ||
            destination.UserInfo.Length != 0 || destination.Fragment.Length != 0 || !Enum.IsDefined(purpose))
            throw new ConnectivityException("invalid-approval");
        lock (_gate)
        {
            EnsureOnline();
            return new(_issuer, _generation, destination, purpose);
        }
    }

    public ExternalRequestLease BeginExternalRequest(ExternalRequestApproval approval, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            EnsureOnline();
            if (approval is null || approval.Issuer != _issuer || approval.Generation != _generation)
                throw new ConnectivityException("approval-required");
            return new(approval.Destination, CancellationTokenSource.CreateLinkedTokenSource(_requests.Token, cancellationToken));
        }
    }

    public void SetOffline(bool offline)
    {
        CancellationTokenSource old;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_offline == offline) return;
            _offline = offline; _generation++;
            old = _requests; _requests = new();
        }
        CancelAndDispose(old);
    }

    private void EnsureOnline()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_offline) throw new ConnectivityException("offline");
    }
    private static void CancelAndDispose(CancellationTokenSource source)
    {
        try { source.Cancel(); }
        catch (AggregateException) { throw new ConnectivityException("transfer-cancellation"); }
        finally { source.Dispose(); }
    }
    public void Dispose()
    {
        CancellationTokenSource old;
        lock (_gate) { if (_disposed) return; _disposed = true; old = _requests; }
        CancelAndDispose(old);
    }
}

public sealed class ConnectivityException(string stage) : Exception($"Application connectivity operation failed at {stage}.")
{
    public string Stage { get; } = stage;
}
