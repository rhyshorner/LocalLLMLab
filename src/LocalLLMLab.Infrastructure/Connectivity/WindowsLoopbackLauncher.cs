using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Infrastructure.Processes;
using LocalLLMLab.Infrastructure.Inference;

namespace LocalLLMLab.Infrastructure.Connectivity;

public sealed class WindowsLoopbackLauncher : IProtectedLocalProcessLauncher
{
    private readonly IProcessLauncher _launcher;
    private readonly Action<int>? _reservationReleased;
    public WindowsLoopbackLauncher(IProcessLauncher? launcher = null) : this(launcher ?? new WindowsProcessLauncher(), null) { }
    internal WindowsLoopbackLauncher(IProcessLauncher launcher, Action<int>? reservationReleased)
    { _launcher = launcher; _reservationReleased = reservationReleased; }

    public async Task<IProtectedLocalSession> StartAsync(ProcessLaunchRequest runtime, LocalEndpointOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows endpoint ownership is required.");
        ArgumentNullException.ThrowIfNull(runtime);
        options ??= new();
        TimeSpan startup = options.StartupTimeout ?? TimeSpan.FromSeconds(30);
        TimeSpan timeout = options.RequestTimeout ?? TimeSpan.FromSeconds(5);
        WindowsProcessLauncher.ValidateTimeout(startup, false); WindowsProcessLauncher.ValidateTimeout(timeout, false);
        if (options.MaximumResponseBytes <= 0 || options.ReadinessPath is not ("/health" or "/v1/health")) throw new EndpointSecurityException("invalid-options");
        // Own these settings; reject command-line aliases/equality syntax and environment overrides.
        string[] reserved = ["--host", "--port", "--api-key", "--api-key-file", "--api-prefix", "--ssl-key-file", "--ssl-cert-file", "--connect", "--reuse-port"];
        string[] arguments = runtime.Arguments.ToArray();
        var environment = new Dictionary<string, string>(runtime.Environment, StringComparer.OrdinalIgnoreCase);
        if (arguments.Any(a => a is null || reserved.Contains(a.Split('=')[0], StringComparer.Ordinal)) ||
            environment.Keys.Any(k => k.StartsWith("LLAMA_", StringComparison.OrdinalIgnoreCase) &&
                (k.Contains("HOST", StringComparison.OrdinalIgnoreCase) || k.Contains("PORT", StringComparison.OrdinalIgnoreCase) ||
                 k.Contains("API_KEY", StringComparison.OrdinalIgnoreCase) || k.Contains("SSL", StringComparison.OrdinalIgnoreCase) ||
                 k.Contains("API_PREFIX", StringComparison.OrdinalIgnoreCase) || k.Contains("CONNECT", StringComparison.OrdinalIgnoreCase))))
            throw new EndpointSecurityException("reserved-security-setting");
        EphemeralCredential? credential = null;
        IOwnedProcess? owned = null;
        ProtectedLocalSession? session = null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(startup);
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            int port = WindowsTcpOwnership.SelectPort(options.Port);
            _reservationReleased?.Invoke(port); // Test seam for the real release-to-bind race; never a reservation guarantee.
            credential = EphemeralCredential.Create(runtime.WorkingDirectory);
            string[] secured = [.. arguments, "--host", "127.0.0.1", "--port", port.ToString(System.Globalization.CultureInfo.InvariantCulture), "--api-key-file", credential.FilePath];
            owned = await _launcher.StartAsync(runtime with { Arguments = secured, Environment = environment }, deadline.Token).ConfigureAwait(false);
            if (owned is not WindowsOwnedProcess windows) throw new EndpointSecurityException("unsupported-owner");
            session = new ProtectedLocalSession(windows, credential, port, timeout, options.MaximumResponseBytes);
            owned = null; credential = null; // Session now owns both resources, including failure cleanup.
            await session.WaitReadyAsync(options.ReadinessPath, deadline.Token).ConfigureAwait(false);
            return session;
        }
        catch (Exception error)
        {
            try
            {
                if (session is not null) await session.DisposeAsync().ConfigureAwait(false);
                else
                {
                    try { if (owned is not null) await owned.DisposeAsync().ConfigureAwait(false); }
                    finally { credential?.Dispose(); }
                }
            }
            catch { throw new EndpointSecurityException("startup-cleanup"); }
            if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
            if (deadline.IsCancellationRequested) throw new EndpointSecurityException("startup-timeout");
            if (error is EndpointSecurityException) throw;
            throw new EndpointSecurityException("startup");
        }
    }
}

internal sealed partial class ProtectedLocalSession : IManagedLocalSession
{
    private readonly WindowsOwnedProcess _owned;
    private readonly EphemeralCredential _credential;
    private readonly HttpClient _client;
    private readonly TimeSpan _timeout;
    private readonly int _maximumBytes;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _gate = new();
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _dispose;
    private int _active;
    public int ProcessId => _owned.Id;
    public int Port { get; }
    internal string CredentialFilePath => _credential.FilePath;

    public Task<int> WaitForExitAsync(CancellationToken cancellationToken = default) => _owned.WaitForExitAsync(cancellationToken);

    public async Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default)
    {
        try { return await _owned.ShutdownAsync(options, cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            // Cancellation expedites owned cleanup; still obtain its actual result before releasing ownership.
            return await _owned.ShutdownAsync(options, CancellationToken.None).ConfigureAwait(false);
        }
    }

    internal ProtectedLocalSession(WindowsOwnedProcess owned, EphemeralCredential credential, int port, TimeSpan timeout, int maximumBytes)
    {
        _owned = owned; _credential = credential; Port = port; _timeout = timeout; _maximumBytes = maximumBytes;
        var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = timeout };
        handler.ConnectCallback = async (context, token) =>
        {
            if (context.DnsEndPoint.Host != "127.0.0.1" || context.DnsEndPoint.Port != Port) throw new EndpointSecurityException("unexpected-destination");
            if (!WindowsTcpOwnership.VerifyListener(_owned, Port)) throw new EndpointSecurityException("owned-listener-missing");
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, Port), token).ConfigureAwait(false);
                WindowsTcpOwnership.VerifyConnection(_owned, Port, ((IPEndPoint)socket.LocalEndPoint!).Port);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch { socket.Dispose(); throw; }
        };
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    internal async Task WaitReadyAsync(string path, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (!WindowsTcpOwnership.VerifyListener(_owned, Port)) { await Task.Delay(25, token).ConfigureAwait(false); continue; }
            LocalReply health = await SendAsync(new(path), token).ConfigureAwait(false);
            bool ready = ValidateHealth(health);
            if (ready)
            {
                LocalReply authenticated = await SendAsync(new("/props"), token).ConfigureAwait(false);
                if (authenticated.StatusCode != 200) throw new EndpointSecurityException("authenticated-readiness");
                return; // Exact owned listener + bound connection + private authenticated request, not health alone.
            }
            await Task.Delay(25, token).ConfigureAwait(false);
        }
    }

    private static bool ValidateHealth(LocalReply reply)
    {
        try
        {
            using var document = JsonDocument.Parse(reply.Content);
            var root = document.RootElement;
            if (reply.StatusCode == 200 && root.EnumerateObject().Count() == 1 && root.GetProperty("status").GetString() == "ok") return true;
            if (reply.StatusCode == 503 && root.EnumerateObject().Count() == 1)
            {
                var error = root.GetProperty("error");
                if (error.EnumerateObject().Count() == 3 && error.GetProperty("code").GetInt32() == 503 &&
                    error.GetProperty("message").GetString() == "Loading model" && error.GetProperty("type").GetString() == "unavailable_error") return false;
            }
        }
        catch (Exception) { }
        throw new EndpointSecurityException("readiness-disclosure");
    }

    public async Task<LocalReply> SendAsync(LocalRequest request, CancellationToken cancellationToken = default)
    {
        Uri address = ValidateRequest(request);
        CancellationTokenSource cancellation;
        string key;
        lock (_gate)
        {
            if (_dispose is not null) throw new EndpointSecurityException("session-closed");
            cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            cancellation.CancelAfter(_timeout); key = _credential.Value; _active++;
        }
        using (cancellation)
        try
        {
            using var message = CreateMessage(request, address, key);
            using var response = await OpenResponseAsync(message, cancellation.Token).ConfigureAwait(false);
            using var stream = await response.Content.ReadAsStreamAsync(cancellation.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            byte[] block = new byte[Math.Min(16384, _maximumBytes)];
            int read;
            while ((read = await stream.ReadAsync(block, cancellation.Token).ConfigureAwait(false)) != 0)
            {
                if (buffer.Length + read > _maximumBytes) throw new EndpointSecurityException("response-too-large");
                buffer.Write(block, 0, read);
            }
            string text = Encoding.UTF8.GetString(buffer.ToArray());
            if (text.Contains(key, StringComparison.Ordinal)) throw new EndpointSecurityException("credential-in-response");
            return new((int)response.StatusCode, text);
        }
        catch (Exception error) { throw Sanitise(error, cancellationToken, cancellation); }
        finally { CompleteRequest(); }
    }

    private Uri ValidateRequest(LocalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(request.Path) || !request.Path.StartsWith('/') || request.Path.StartsWith("//", StringComparison.Ordinal) ||
            request.Path.Contains('\\') || request.Path.Contains('%') || request.Path.Any(char.IsControl) || request.Path.Contains('#') || !Enum.IsDefined(request.Method))
            throw new EndpointSecurityException("unexpected-destination");
        Uri address;
        try { address = new Uri(new Uri($"http://127.0.0.1:{Port}/"), request.Path); }
        catch { throw new EndpointSecurityException("unexpected-destination"); }
        if (address.Scheme != "http" || address.Host != "127.0.0.1" || address.Port != Port || address.UserInfo.Length != 0)
            throw new EndpointSecurityException("unexpected-destination");
        ValidateGenerationBound(address.AbsolutePath, request);
        return address;
    }

    private static HttpRequestMessage CreateMessage(LocalRequest request, Uri address, string key)
    {
        var message = new HttpRequestMessage(request.Method == LocalRequestMethod.Get ? HttpMethod.Get : HttpMethod.Post, address);
        message.Version = HttpVersion.Version11; message.VersionPolicy = HttpVersionPolicy.RequestVersionExact;
        message.Headers.ConnectionClose = true;
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (request.JsonBody is not null) message.Content = new StringContent(request.JsonBody, Encoding.UTF8, "application/json");
        return message;
    }

    private async Task<HttpResponseMessage> OpenResponseAsync(HttpRequestMessage message, CancellationToken token)
    {
        if (!WindowsTcpOwnership.VerifyListener(_owned, Port)) throw new EndpointSecurityException("owned-listener-missing");
        var response = await _client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if ((int)response.StatusCode is >= 300 and < 400 || response.Content.Headers.ContentLength > _maximumBytes)
        {
            response.Dispose();
            throw new EndpointSecurityException((int)response.StatusCode is >= 300 and < 400 ? "redirect-blocked" : "response-too-large");
        }
        return response;
    }

    private Exception Sanitise(Exception error, CancellationToken caller, CancellationTokenSource cancellation)
    {
        if (error is OperationCanceledException)
            return caller.IsCancellationRequested ? new OperationCanceledException(caller)
                : new EndpointSecurityException(_lifetime.IsCancellationRequested ? "session-closed" : "request-timeout");
        if (error is EndpointSecurityException) return error;
        if (error is HttpRequestException http)
        {
            for (Exception? cause = http.InnerException; cause is not null; cause = cause.InnerException)
                if (cause is EndpointSecurityException security) return new EndpointSecurityException(security.Stage);
            return new EndpointSecurityException("transport-" + http.HttpRequestError);
        }
        return new EndpointSecurityException(cancellation.IsCancellationRequested ? "request-timeout" : "local-transport-" + error.GetType().Name);
    }

    private void CompleteRequest()
    {
        lock (_gate) { _active--; if (_active == 0 && _dispose is not null) _drained.TrySetResult(); }
    }

    private static void ValidateGenerationBound(string path, LocalRequest request)
    {
        if (request.Method != LocalRequestMethod.Post || path is not ("/completion" or "/completions" or "/v1/completions" or "/chat/completions" or "/v1/chat/completions")) return;
        try
        {
            using var document = JsonDocument.Parse(request.JsonBody ?? "{}");
            string required = path == "/completion" ? "n_predict" : "max_tokens";
            if (!document.RootElement.TryGetProperty(required, out _) || document.RootElement.TryGetProperty("max_completion_tokens", out _))
                throw new EndpointSecurityException("generation-limit");
            bool found = false; int? previous = null;
            foreach (string key in new[] { "n_predict", "max_tokens" })
                if (document.RootElement.TryGetProperty(key, out var value))
                {
                    if (!value.TryGetInt32(out int count) || count <= 0 || previous is int prior && prior != count) throw new EndpointSecurityException("generation-limit");
                    found = true; previous = count;
                }
            if (found) return;
        }
        catch (EndpointSecurityException) { throw; }
        catch { }
        throw new EndpointSecurityException("generation-limit");
    }

    public ValueTask DisposeAsync()
    {
        TaskCompletionSource? start = null;
        Task result;
        lock (_gate)
        {
            if (_dispose is null) { start = new(TaskCreationOptions.RunContinuationsAsynchronously); _dispose = start.Task; }
            result = _dispose;
        }
        if (start is not null) _ = FinishDisposeAsync(start);
        return new(result);
    }
    private async Task FinishDisposeAsync(TaskCompletionSource completion)
    {
        try { await DisposeCoreAsync().ConfigureAwait(false); completion.TrySetResult(); }
        catch (Exception error) { completion.TrySetException(error); }
    }
    private async Task DisposeCoreAsync()
    {
        Exception? failure = null;
        try { _lifetime.Cancel(); } catch { failure = new EndpointSecurityException("request-cancellation"); }
        try { _client.Dispose(); } catch { failure = new EndpointSecurityException("client-cleanup"); }
        lock (_gate) if (_active == 0) _drained.TrySetResult();
        // Generation may have a long request deadline; shutdown drain remains independently bounded.
        try { await _drained.Task.WaitAsync(TimeSpan.FromMilliseconds(Math.Min(_timeout.TotalMilliseconds, 5000))).ConfigureAwait(false); }
        catch { failure = new EndpointSecurityException("request-drain"); }
        try { await _owned.DisposeAsync().ConfigureAwait(false); }
        catch { failure = new EndpointSecurityException("owned-process-cleanup"); }
        finally
        {
            try { _credential.Dispose(); } catch { failure = new EndpointSecurityException("credential-cleanup"); }
            _lifetime.Dispose();
        }
        if (failure is not null) throw failure;
    }
}
