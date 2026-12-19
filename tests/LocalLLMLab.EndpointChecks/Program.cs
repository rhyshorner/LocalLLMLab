using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.EndpointChecks;

internal static class Program
{
    private static string Root = "", Repository = "", Hash = "";
    private static readonly List<string> Results = new();
    private static string Step = "startup";
    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
    private static string DirectoryFor(string name) { string path = Path.Combine(Root, name); Directory.CreateDirectory(path); return path; }
    private static Dictionary<string, string> EnvironmentFor(string path) => new()
    { ["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows), ["TEMP"] = path, ["TMP"] = path };
    private static ProcessLaunchRequest FixtureRequest(string path, string mode = "standard", params string[] extra) =>
        new(Environment.ProcessPath!, Hash, new[] { "fixture", mode }.Concat(extra).ToArray(), path, EnvironmentFor(path));
    private static LocalEndpointOptions Options(int port = 0, int requestMs = 1000, int startupMs = 5000) =>
        new(port, TimeSpan.FromMilliseconds(startupMs), TimeSpan.FromMilliseconds(requestMs));

    private static async Task<Exception> Rejected(Func<Task> action, Func<Exception, bool>? predicate = null)
    {
        try { await action(); }
        catch (Exception error) { Check(predicate?.Invoke(error) ?? error is EndpointSecurityException, "Unexpected rejection classification."); return error; }
        throw new InvalidOperationException("Expected rejection was not observed.");
    }
    private static void NoKeys(string path) => Check(!Directory.EnumerateFiles(path, "*.key", SearchOption.AllDirectories).Any(), "Credential file remains.");

    private static async Task<int> RawStatus(int port, string? key)
    {
        using var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/props");
        if (key is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await client.SendAsync(request); return (int)response.StatusCode;
    }

    private static async Task VerifyLocal()
    {
        string path = DirectoryFor("local");
        var capture = new TcpListener(IPAddress.Loopback, 0); capture.Start();
        int targetPort = ((IPEndPoint)capture.LocalEndpoint).Port;
        string? proxyBefore = Environment.GetEnvironmentVariable("HTTP_PROXY");
        string? allProxyBefore = Environment.GetEnvironmentVariable("ALL_PROXY");
        string previousKey = "";
        int previousPort;
        try
        {
            Environment.SetEnvironmentVariable("HTTP_PROXY", $"http://127.0.0.1:{targetPort}");
            Environment.SetEnvironmentVariable("ALL_PROXY", $"http://127.0.0.1:{targetPort}");
            Step = "local-session-start";
            var session = (ProtectedLocalSession)await new WindowsLoopbackLauncher().StartAsync(FixtureRequest(path, "standard", "--target-port", targetPort.ToString()), Options(requestMs: 150));
            previousPort = session.Port;
            try
            {
                previousKey = File.ReadAllText(session.CredentialFilePath).Trim();
                var acl = new FileInfo(session.CredentialFilePath).GetAccessControl();
                var sid = WindowsIdentity.GetCurrent().User!;
                Check(acl.AreAccessRulesProtected && acl.GetOwner(typeof(SecurityIdentifier))?.Equals(sid) == true &&
                    acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(r => r.IdentityReference.Equals(sid)), "Credential permissions too broad.");
                Step = "local-session-requests";
                Check((await session.SendAsync(new("/props"))).StatusCode == 200, "Protected request failed.");
                Step = "negative-authentication";
                Check(await RawStatus(session.Port, null) == 401 && await RawStatus(session.Port, "incorrect-test") == 401, "Negative authentication failed.");
                foreach (string invalid in new[] { "https://example.invalid/", "//example.invalid/", "/%2f%2fexample.invalid/" })
                    await Rejected(async () => await session.SendAsync(new(invalid)));
                Step = "redirect";
                await Rejected(async () => await session.SendAsync(new("/redirect")), e => e is EndpointSecurityException p && p.Stage == "redirect-blocked");
                Check(!capture.Pending(), "Proxy or redirect received an unexpected connection.");
                await Rejected(async () => await session.SendAsync(new("/completion", LocalRequestMethod.Post, "{}")));
                await Rejected(async () => await session.SendAsync(new("/completion", LocalRequestMethod.Post, "{\"n_predict\":-1}")));
                Step = "bounded-synthetic-request";
                Check((await session.SendAsync(new("/completion", LocalRequestMethod.Post, "{\"n_predict\":2}"))).StatusCode == 200, "Explicit generation bound rejected.");
                Step = "credential-redaction";
                Exception redacted = await Rejected(async () => await session.SendAsync(new("/error-echo")));
                Check(!redacted.ToString().Contains(previousKey), "Credential entered diagnostics.");
                Step = "local-session-timeouts";
                await Rejected(async () => await session.SendAsync(new("/slow")), e => e is EndpointSecurityException p && p.Stage == "request-timeout");
                using var cancel = new CancellationTokenSource(30);
                await Rejected(async () => await session.SendAsync(new("/slow"), cancel.Token), e => e is OperationCanceledException);
                Task<LocalReply> pending = session.SendAsync(new("/slow"));
                await Task.Delay(20);
                await Task.WhenAll(session.DisposeAsync().AsTask(), session.DisposeAsync().AsTask());
                await Rejected(async () => await pending);
            }
            finally { await session.DisposeAsync(); }
            NoKeys(path);
            Check(!WindowsTcpOwnership.Snapshot().Any(r => r.State == 2 && r.Port == previousPort), "Synthetic listener remains.");
        }
        finally { capture.Stop(); Environment.SetEnvironmentVariable("HTTP_PROXY", proxyBefore); Environment.SetEnvironmentVariable("ALL_PROXY", allProxyBefore); }
        string next = DirectoryFor("rotation");
        await using (var session = await new WindowsLoopbackLauncher().StartAsync(FixtureRequest(next), Options()))
        {
            Check(await RawStatus(session.Port, previousKey) == 401 && (await session.SendAsync(new("/props"))).StatusCode == 200, "Previous key was not rejected by new session.");
        }
        previousKey = ""; NoKeys(next);
        Results.Add("PASS exact owned listener/connection, protected readiness, credential ACL/lifetime/rotation, redirect/proxy/destination and generation guards, redaction, timeout/cancellation/disposal");
    }

    private sealed class RecordingLauncher : IProcessLauncher
    {
        internal IOwnedProcess? Last;
        public async Task<IOwnedProcess> StartAsync(ProcessLaunchRequest request, CancellationToken cancellationToken = default) =>
            Last = await new WindowsProcessLauncher().StartAsync(request, cancellationToken);
    }
    private static async Task VerifyFailures()
    {
        var occupied = new TcpListener(IPAddress.Loopback, 0); occupied.Start();
        try
        {
            int port = ((IPEndPoint)occupied.LocalEndpoint).Port;
            var recorded = new RecordingLauncher(); string path = DirectoryFor("occupied");
            await Rejected(async () => { await using var session = await new WindowsLoopbackLauncher(recorded).StartAsync(FixtureRequest(path), Options(port)); });
            Check(recorded.Last is null && !occupied.Pending(), "Occupied listener was adopted or contacted."); NoKeys(path);
        }
        finally { occupied.Stop(); }
        var raceRecorded = new RecordingLauncher(); TcpListener? foreign = null;
        string race = DirectoryFor("race");
        try
        {
            var launcher = new WindowsLoopbackLauncher(raceRecorded, port => { foreign = new(IPAddress.Loopback, port); foreign.Start(); });
            await Rejected(async () => { await using var session = await launcher.StartAsync(FixtureRequest(race, "idle"), Options()); });
            Check(foreign is not null && !foreign.Pending(), "Foreign listener received authentication/health request.");
            Check(raceRecorded.Last is not null && raceRecorded.Last.WaitForExitAsync().IsCompleted, "Race failure leaked owned process."); NoKeys(race);
        }
        finally { foreign?.Stop(); }
        foreach (string mode in new[] { "exit", "never-ready", "bad-health" })
        {
            var recorded = new RecordingLauncher(); string path = DirectoryFor(mode);
            await Rejected(async () => { await using var session = await new WindowsLoopbackLauncher(recorded).StartAsync(FixtureRequest(path, mode), Options(startupMs: 600)); });
            Check(recorded.Last is null || recorded.Last.WaitForExitAsync().IsCompleted, "Startup failure leaked process."); NoKeys(path);
        }
        string cancellation = DirectoryFor("startup-cancel"); var cancelled = new RecordingLauncher();
        using var token = new CancellationTokenSource(100);
        await Rejected(async () => { await using var session = await new WindowsLoopbackLauncher(cancelled).StartAsync(FixtureRequest(cancellation, "never-ready"), Options(), token.Token); }, e => e is OperationCanceledException);
        Check(cancelled.Last is null || cancelled.Last.WaitForExitAsync().IsCompleted, "Startup cancellation leaked process."); NoKeys(cancellation);
        Results.Add("PASS occupied port and release-to-bind race without contacting/terminating unrelated listener; failed readiness/startup/cancellation clean up process and credential");
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> operation) : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { Calls++; Check(request.Headers.Authorization is null, "External transfer received a local credential."); return operation(request, token); }
    }
    private sealed class WaitingBody(TaskCompletionSource started) : Stream
    {
        private bool _first = true;
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        { if (_first) { _first = false; buffer.Span[0] = 1; return 1; } started.TrySetResult(); await Task.Delay(Timeout.Infinite, token); return 0; }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    private static async Task VerifyConnectivity()
    {
        using var policy = new ConnectivityPolicy();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WaitingBody(ready)) }));
        using var transfer = new ApprovedExternalTransfer(policy, handler); using var destination = new MemoryStream();
        await Rejected(async () => await transfer.CopyAsync(null!, destination, 16, TimeSpan.FromSeconds(2)), e => e is ConnectivityException);
        Check(handler.Calls == 0, "Unauthorised transfer reached transport.");
        ExternalRequestApproval approval = policy.ApproveExternalRequest(new Uri("https://example.invalid/pinned-artifact"), ExternalRequestPurpose.ArtifactAcquisition);
        Task<long> active = transfer.CopyAsync(approval, destination, 16, TimeSpan.FromSeconds(2));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));
        policy.SetOffline(true);
        await Rejected(async () => await active, e => e is ConnectivityException p && p.Stage == "offline-or-revoked");
        Check(destination.Length == 1, "In-flight cancellation boundary not exercised.");
        await Rejected(async () => await transfer.CopyAsync(approval, destination, 16, TimeSpan.FromSeconds(1)), e => e is ConnectivityException p && p.Stage == "offline");
        policy.SetOffline(false);
        await Rejected(async () => await transfer.CopyAsync(approval, destination, 16, TimeSpan.FromSeconds(1)), e => e is ConnectivityException p && p.Stage == "approval-required");
        Check(handler.Calls == 1, "Revoked transfer silently restarted.");
        using var otherPolicy = new ConnectivityPolicy();
        await Rejected(async () => { using var invalid = otherPolicy.BeginExternalRequest(approval); await Task.CompletedTask; }, e => e is ConnectivityException);
        var redirect = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://unexpected.invalid/") } }));
        using var redirectTransfer = new ApprovedExternalTransfer(policy, redirect);
        var update = policy.ApproveExternalRequest(new Uri("https://example.invalid/update"), ExternalRequestPurpose.ManualUpdateCheck);
        await Rejected(async () => await redirectTransfer.CopyAsync(update, destination, 16, TimeSpan.FromSeconds(1)), e => e is ConnectivityException p && p.Stage == "redirect-blocked");
        Check(redirect.Calls == 1, "External redirect followed.");
        var success = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.ASCII.GetBytes("test")) }));
        using var successTransfer = new ApprovedExternalTransfer(policy, success);
        using var output = new MemoryStream();
        Check(await successTransfer.CopyAsync(update, output, 4, TimeSpan.FromSeconds(1)) == 4, "Approved transfer failed.");
        var timeoutHandler = new Handler(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new(HttpStatusCode.OK); });
        using var timed = new ApprovedExternalTransfer(policy, timeoutHandler);
        await Rejected(async () => await timed.CopyAsync(update, destination, 16, TimeSpan.FromMilliseconds(30)), e => e is ConnectivityException p && p.Stage == "transfer-timeout");
        Results.Add("PASS controlled default, explicit-purpose HTTPS approval, unauthorised/offline blocking, in-flight body cancellation, stale/foreign approval rejection, no automatic resume, redirect and timeout controls (synthetic transport; no internet)");
    }

    private static async Task VerifyRuntime()
    {
        string path = DirectoryFor("runtime");
        string runtime = Path.Combine(Repository, "runtimes/llama.cpp-b12858/llama-server.exe");
        string model = Path.Combine(Repository, "models/qwen2.5-0.5b-instruct-q4_k_m.gguf");
        var environment = EnvironmentFor(path);
        foreach (string name in new[] { "LLAMA_CACHE", "HF_HOME", "XDG_CACHE_HOME", "LOCALAPPDATA", "APPDATA" })
        { string directory = Path.Combine(path, name); Directory.CreateDirectory(directory); environment[name] = directory; }
        string[] arguments = ["--model", model, "--offline", "--device", "none", "--gpu-layers", "0", "--ctx-size", "1024", "--threads", "2", "--threads-batch", "2", "--predict", "16", "--parallel", "1", "--batch-size", "128", "--ubatch-size", "128", "--timeout", "15", "--no-webui", "--no-warmup", "--fit", "off", "--no-context-shift"];
        int pid, port;
        await using (var session = await new WindowsLoopbackLauncher().StartAsync(new(runtime, "aee31eb6860c9a12a98b72f35a579001581db513c94db13f8b1e29cb91b12801", arguments, path, environment), Options(startupMs: 30000, requestMs: 3000)))
        {
            pid = session.ProcessId; port = session.Port;
            using var policy = new ConnectivityPolicy(); policy.SetOffline(true);
            Check((await session.SendAsync(new("/props"))).StatusCode == 200, "Local session failed in application offline mode.");
            var rows = WindowsTcpOwnership.Snapshot().Where(r => r.ProcessId == pid).ToArray();
            Check(rows.Any(r => r.State == 2 && r.Port == port && r.Address.Equals(IPAddress.Loopback)), "Owned runtime listener not observed.");
            Results.Add($"OBSERVED runtime TCP snapshot: listeners={rows.Count(r => r.State == 2)}, non-loopback non-listening rows={rows.Count(r => r.State != 2 && !IPAddress.IsLoopback(r.RemoteAddress))}; not egress enforcement or packet capture");
        }
        Check(!WindowsTcpOwnership.Snapshot().Any(r => r.State == 2 && r.Port == port), "Runtime listener remains."); NoKeys(path);
        Results.Add($"PASS production lifecycle + endpoint runtime smoke, owned connection identity, protected readiness, offline local use and cleanup; pid={pid}; port={port}");
    }

    public static async Task<int> Main(string[] args)
    {
        if (args[0] == "fixture") return await Fixture.Run(args);
        Repository = Path.GetFullPath(args[0]); Root = Path.Combine(Repository, "temp", "endpoint-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Root);
        string evidence = Path.Combine(Repository, "results", "phase2d-validation"); Directory.CreateDirectory(evidence);
        int code = 0;
        try
        {
            Check(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), "Ordinary user required.");
            Hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Environment.ProcessPath!)));
            await VerifyLocal();
            if (!args.Contains("--local-only")) { await VerifyFailures(); await VerifyConnectivity(); await VerifyRuntime(); }
            NoKeys(Root);
        }
        catch (Exception error)
        {
            code = 1;
            Results.Add("check=" + Step);
            Results.Add(error switch { EndpointSecurityException e => "FAIL endpoint stage=" + e.Stage, ConnectivityException e => "FAIL connectivity stage=" + e.Stage, ProcessLifecycleException e => "FAIL lifecycle stage=" + e.Stage, _ => "FAIL " + error.GetType().Name + ": " + error.Message });
        }
        finally
        {
            Results.Add("fixture-root=" + Root);
            File.WriteAllLines(Path.Combine(evidence, "results-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + ".txt"), Results);
            foreach (string result in Results) Console.WriteLine(result);
        }
        return code;
    }
}
