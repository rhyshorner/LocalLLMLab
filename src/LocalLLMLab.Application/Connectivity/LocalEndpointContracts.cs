using LocalLLMLab.Application.Processes;

namespace LocalLLMLab.Application.Connectivity;

public sealed record LocalEndpointOptions(
    int Port = 0,
    TimeSpan? StartupTimeout = null,
    TimeSpan? RequestTimeout = null,
    int MaximumResponseBytes = 1024 * 1024,
    string ReadinessPath = "/health");

public enum LocalRequestMethod { Get, Post }
public sealed record LocalRequest(string Path, LocalRequestMethod Method = LocalRequestMethod.Get, string? JsonBody = null)
{
    public override string ToString() => "Private local request.";
}

// Response bodies may contain private data; ordinary formatting must never print them.
public sealed class LocalReply(int statusCode, string content)
{
    public int StatusCode { get; } = statusCode;
    public string Content { get; } = content;
    public override string ToString() => $"Local response (HTTP {StatusCode}).";
}

public interface IProtectedLocalSession : IAsyncDisposable
{
    int ProcessId { get; }
    int Port { get; }
    Task<LocalReply> SendAsync(LocalRequest request, CancellationToken cancellationToken = default);
}

public interface IProtectedLocalProcessLauncher
{
    /// <summary>Host/port/key-file arguments are supplied by this boundary, not by runtime.Arguments.</summary>
    Task<IProtectedLocalSession> StartAsync(ProcessLaunchRequest runtime, LocalEndpointOptions? options = null,
        CancellationToken cancellationToken = default);
}

public sealed class EndpointSecurityException(string stage) : Exception($"Local endpoint operation failed at {stage}.")
{
    public string Stage { get; } = stage;
}
