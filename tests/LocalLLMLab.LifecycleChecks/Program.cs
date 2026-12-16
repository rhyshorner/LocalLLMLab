using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.LifecycleChecks;

internal static class Program
{
    private static readonly ProcessShutdownOptions Immediate = new(TimeSpan.Zero, TimeSpan.FromSeconds(5));
    private static string Exe => Environment.ProcessPath!;
    private static string RunRoot;
    private static string SelfHash;
    private static readonly List<string> Results = new();

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }
    private static string NewRun(string name)
    {
        string path = Path.Combine(RunRoot, name); Directory.CreateDirectory(path); return path;
    }
    private static Dictionary<string, string> ChildEnvironment(string path) => new(StringComparer.OrdinalIgnoreCase)
    {
        ["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        ["TEMP"] = path, ["TMP"] = path, ["CHILD_SENTINEL"] = "explicit-value",
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1", ["DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE"] = "true"
    };
    private static ProcessLaunchRequest Request(string path, string mode, ProcessResourceLimits resources = null) =>
        new(Exe, SelfHash, new[] { mode, path }, path, ChildEnvironment(path), resources);

    private static async Task WaitFile(string path, TimeSpan? limit = null)
    {
        var clock = Stopwatch.StartNew();
        while (!File.Exists(path))
        {
            if (clock.Elapsed > (limit ?? TimeSpan.FromSeconds(5))) throw new TimeoutException("Synthetic readiness deadline.");
            await Task.Delay(20);
        }
    }
    private static async Task<Process> Witness(string identityPath)
    {
        await WaitFile(identityPath);
        var clock = Stopwatch.StartNew();
        while (true)
        {
            string[] parts = File.ReadAllText(identityPath).Split('|');
            if (parts.Length == 2 && int.TryParse(parts[0], out int id) && long.TryParse(parts[1], out long ticks))
            {
                var process = Process.GetProcessById(id); _ = process.Handle;
                Check(process.StartTime.ToUniversalTime().Ticks == ticks, "Synthetic identity mismatch.");
                return process;
            }
            if (clock.Elapsed > TimeSpan.FromSeconds(2)) throw new TimeoutException("Synthetic identity write deadline.");
            await Task.Delay(10);
        }
    }
    private static async Task ExpectFailure(Func<Task> action, Func<Exception, bool> expected)
    {
        try { await action(); }
        catch (Exception error) { Check(expected(error), "Unexpected failure classification."); return; }
        throw new InvalidOperationException("Expected rejection was not observed.");
    }
    private static async Task VerifyHandleRelease()
    {
        string path = NewRun("release");
        foreach (string file in Directory.EnumerateFiles(Path.GetDirectoryName(Exe)!))
            if (Path.GetExtension(file) is ".exe" or ".dll" or ".json") File.Copy(file, Path.Combine(path, Path.GetFileName(file)));
        string executable = Path.Combine(path, Path.GetFileName(Exe));
        int before;
        using (var self = Process.GetCurrentProcess()) before = self.HandleCount;
        var process = await new WindowsProcessLauncher().StartAsync(Request(path, "sentinel") with { ExecutablePath = executable });
        try
        {
            await WaitFile(Path.Combine(path, "sentinel.identity"));
            bool writeDenied = false;
            try { using var write = new FileStream(executable, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); }
            catch (IOException) { writeDenied = true; }
            Check(writeDenied, "Running executable verification lock was not retained.");
        }
        finally { await process.DisposeAsync(); }
        File.Move(executable, executable + ".moved");
        using (var exclusive = new FileStream(executable + ".moved", FileMode.Open, FileAccess.Read, FileShare.None)) { }
        int after;
        using (var self = Process.GetCurrentProcess()) after = self.HandleCount;
        // First use loads framework/crypto/thread-pool resources, so use the warmed process
        // for the native-handle leak observation; do not hide leaks behind forced GC.
        File.Move(executable + ".moved", executable);
        string secondPath = Path.Combine(path, "second"); Directory.CreateDirectory(secondPath);
        var second = await new WindowsProcessLauncher().StartAsync(Request(secondPath, "sentinel") with { ExecutablePath = executable });
        try { await WaitFile(Path.Combine(secondPath, "sentinel.identity")); }
        finally { await second.DisposeAsync(); }
        int warmAfter;
        using (var self = Process.GetCurrentProcess()) warmAfter = self.HandleCount;
        Check(warmAfter <= after, "Warmed contained lifecycle retained native handles.");
        Results.Add($"PASS executable lock/release and warmed handle check; coldBefore={before}, warmBefore={after}, warmAfter={warmAfter}; no forced GC");
    }

    private static async Task VerifyArgumentsAndNormalExit()
    {
        string path = NewRun("arguments");
        string[] values = ["", "with space", "quote\"value", "tail\\", "mixed\\\"quote", "line\nbreak", "Unicode Ω"];
        string previous = Environment.GetEnvironmentVariable("PARENT_PRIVATE_SENTINEL");
        Environment.SetEnvironmentVariable("PARENT_PRIVATE_SENTINEL", "must-not-inherit");
        try
        {
            var request = Request(path, "arguments") with { Arguments = new[] { "arguments", path }.Concat(values).ToArray() };
            await using var process = await new WindowsProcessLauncher().StartAsync(request);
            int code = await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            var stop = await process.ShutdownAsync(new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3)));
            Check(code == 0 && !stop.Forced, "Normal exit incorrectly forced.");
            using var output = JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "arguments.json")));
            Check(output.RootElement.GetProperty("arguments").EnumerateArray().Select(v => v.GetString()).SequenceEqual(values), "Structured arguments changed.");
            Check(output.RootElement.GetProperty("parentAbsent").GetBoolean(), "Parent environment leaked.");
            Check(output.RootElement.GetProperty("childValue").GetString() == "explicit-value", "Explicit environment missing.");
            Check(output.RootElement.GetProperty("workingDirectory").GetString()!.Equals(path, StringComparison.OrdinalIgnoreCase), "Controlled working directory changed.");
        }
        finally { Environment.SetEnvironmentVariable("PARENT_PRIVATE_SENTINEL", previous); }
        Results.Add("PASS structured arguments, explicit environment, natural exit and non-forced shutdown");
    }

    private static async Task VerifyFailures()
    {
        string path = NewRun("failures");
        var launcher = new WindowsProcessLauncher();
        var request = Request(path, "root");
        await ExpectFailure(async () => { await using var p = await launcher.StartAsync(request with { ExpectedSha256 = new string('0', 64) }); },
            e => e is ProcessLifecycleException p && p.Stage == "executable-identity");
        await ExpectFailure(async () => { await using var p = await launcher.StartAsync(request with { Resources = new(CpuRateHundredthsPercent: 0) }); }, e => e is ArgumentException);
        string notExecutable = Path.Combine(path, "not-executable.exe"); File.WriteAllText(notExecutable, "synthetic non-PE fixture");
        string digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(notExecutable)));
        await ExpectFailure(async () => { await using var p = await launcher.StartAsync(request with { ExecutablePath = notExecutable, ExpectedSha256 = digest }); },
            e => e is ProcessLifecycleException p && p.Stage == "create-contained-process");
        foreach (LaunchFault fault in new[] { LaunchFault.InvalidAssignment, LaunchFault.AfterCreate, LaunchFault.Resume })
        {
            string run = NewRun("failure-" + fault);
            Process witness = null;
            try
            {
                var faulty = new WindowsProcessLauncher(TimeSpan.FromSeconds(3), fault, id => { witness = Process.GetProcessById(id); _ = witness.Handle; });
                await ExpectFailure(async () => { await using var p = await faulty.StartAsync(Request(run, "root")); }, e => e is ProcessLifecycleException);
                Check(!File.Exists(Path.Combine(run, "root.identity")), "Failed start executed user code.");
                if (witness is not null) Check(witness.WaitForExit(3000), "Partial-start process leaked.");
            }
            finally { witness?.Dispose(); }
        }
        using var cancelled = new CancellationTokenSource();
        string cancelledPath = NewRun("cancelled-start");
        Process cancelledWitness = null;
        try
        {
            var cancellable = new WindowsProcessLauncher(TimeSpan.FromSeconds(3), LaunchFault.None, id =>
            { cancelledWitness = Process.GetProcessById(id); _ = cancelledWitness.Handle; cancelled.Cancel(); });
            await ExpectFailure(async () => { await using var p = await cancellable.StartAsync(Request(cancelledPath, "root"), cancelled.Token); }, e => e is OperationCanceledException);
            Check(!File.Exists(Path.Combine(cancelledPath, "root.identity")) && cancelledWitness!.WaitForExit(3000), "Start cancellation leaked execution.");
        }
        finally { cancelledWitness?.Dispose(); }
        const string privateMarker = "private-argument-must-not-be-logged";
        var diagnostic = new WindowsProcessLauncher(TimeSpan.FromSeconds(3), LaunchFault.None, _ => throw new IOException(privateMarker));
        await ExpectFailure(async () => { await using var p = await diagnostic.StartAsync(request); },
            e => e is ProcessLifecycleException && !e.ToString().Contains(privateMarker) && e.InnerException is null);
        Results.Add("PASS identity/options/create/assignment/partial-start/resume/cancellation failures and sanitised diagnostics");
    }

    private static async Task VerifyTreeAndConcurrentDispose()
    {
        string unrelatedPath = NewRun("unrelated");
        var start = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("sentinel"); start.ArgumentList.Add(unrelatedPath);
        using var unrelated = Process.Start(start)!; _ = unrelated.Handle;
        try
        {
            await WaitFile(Path.Combine(unrelatedPath, "sentinel.identity"));
            foreach (bool normal in new[] { true, false })
            {
                string path = NewRun(normal ? "normal-tree" : "forced-tree");
                await using var process = await new WindowsProcessLauncher().StartAsync(Request(path, "root"));
                await WaitFile(Path.Combine(path, "root-ready"));
                using var descendant = await Witness(Path.Combine(path, "leaf.identity"));
                if (normal) File.WriteAllText(Path.Combine(path, "root.stop"), "stop");
                var result = await process.ShutdownAsync(new(normal ? TimeSpan.FromSeconds(3) : TimeSpan.Zero, TimeSpan.FromSeconds(3)));
                Check(result.Forced != normal && descendant.WaitForExit(3000), "Tree termination semantics failed.");
                Check(!unrelated.HasExited, "Unrelated process was affected.");
            }
            string concurrentPath = NewRun("concurrent");
            var concurrent = await new WindowsProcessLauncher().StartAsync(Request(concurrentPath, "root"));
            await WaitFile(Path.Combine(concurrentPath, "root-ready"));
            using var leaf = await Witness(Path.Combine(concurrentPath, "leaf.identity"));
            Task<ProcessShutdownResult> shutdown = concurrent.ShutdownAsync(new(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3)));
            await Task.WhenAll(shutdown, concurrent.DisposeAsync().AsTask(), concurrent.DisposeAsync().AsTask()).WaitAsync(TimeSpan.FromSeconds(5));
            Check(shutdown.Result.Forced && leaf.WaitForExit(3000) && !unrelated.HasExited, "Concurrent disposal failed.");
            // Cancellation of a wait must retain ownership; cancellation of shutdown must clean up.
            string cancelPath = NewRun("shutdown-cancel");
            await using var cancelled = await new WindowsProcessLauncher().StartAsync(Request(cancelPath, "sentinel"));
            using var token = new CancellationTokenSource(); token.Cancel();
            await ExpectFailure(async () => await cancelled.WaitForExitAsync(token.Token), e => e is OperationCanceledException);
            await ExpectFailure(async () => await cancelled.ShutdownAsync(new(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3)), token.Token), e => e is OperationCanceledException);
            await cancelled.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
            Check(!unrelated.HasExited, "Unrelated sentinel stopped during cancellation.");
            File.WriteAllText(Path.Combine(unrelatedPath, "sentinel.stop"), "stop");
            Check(unrelated.WaitForExit(3000), "Unrelated sentinel cleanup deadline.");
        }
        finally { if (!unrelated.HasExited) { unrelated.Kill(); unrelated.WaitForExit(3000); } }
        Results.Add("PASS normal/forced descendant cleanup, unrelated preservation, concurrent disposal and cancellation");
    }

    private static async Task VerifyOwnerDeath(bool suspended)
    {
        string path = NewRun(suspended ? "owner-death-suspended" : "owner-death");
        var start = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("owned-owner"); start.ArgumentList.Add(path); start.ArgumentList.Add(suspended ? "suspended" : "running");
        using var owner = Process.Start(start)!; _ = owner.Handle;
        Process root = null, leaf = null;
        try
        {
            root = await Witness(Path.Combine(path, "owned.identity"));
            if (!suspended) leaf = await Witness(Path.Combine(path, "leaf.identity"));
            owner.Kill(); Check(owner.WaitForExit(3000), "Owner kill deadline.");
            Check(root.WaitForExit(3000) && (leaf is null || leaf.WaitForExit(3000)), "Owner death leaked tree.");
            if (suspended) Check(!File.Exists(Path.Combine(path, "root.identity")), "Suspended child ran before owner death.");
        }
        finally
        {
            if (!owner.HasExited) { owner.Kill(); owner.WaitForExit(3000); }
            root?.Dispose(); leaf?.Dispose();
        }
        Results.Add("PASS unexpected owner death " + (suspended ? "before resume" : "with running descendant"));
    }

    private static async Task VerifyResources()
    {
        string path = NewRun("resources"); File.WriteAllText(Path.Combine(path, "resource-mode"), "fixture-only");
        var resources = new ProcessResourceLimits(2, 128UL * 1024 * 1024, 256UL * 1024 * 1024, 2000);
        await using var process = await new WindowsProcessLauncher().StartAsync(Request(path, "root", resources));
        await WaitFile(Path.Combine(path, "root-ready"));
        Check(File.ReadAllText(Path.Combine(path, "process-limit")).StartsWith("rejected"), "Extra worker was not refused.");
        Check(process.Resources == resources, "Resource settings mismatch.");
        await process.ShutdownAsync(Immediate);
        Results.Add("PASS configured OS controls/readback and extra-worker rejection (fixture thresholds only)");
    }

    private static async Task VerifyRuntime(string repository)
    {
        string path = NewRun("runtime");
        string runtime = Path.Combine(repository, "runtimes/llama.cpp-b12858/llama-server.exe");
        string model = Path.Combine(repository, "models/qwen2.5-0.5b-instruct-q4_k_m.gguf");
        Check(File.Exists(runtime) && File.Exists(model), "Previously provisioned artifacts are required; nothing downloaded.");
        // Exact executable identity established by the accepted Phase 2B verified-archive evidence.
        const string serverDigest = "aee31eb6860c9a12a98b72f35a579001581db513c94db13f8b1e29cb91b12801";
        var reservation = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); reservation.Start();
        int port = ((IPEndPoint)reservation.LocalEndpoint).Port; reservation.Stop();
        string keyPath = Path.Combine(path, "session.key");
        string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        IOwnedProcess owned = null;
        try
        {
            File.WriteAllText(keyPath, "");
            var acl = new FileSecurity(); acl.SetAccessRuleProtection(true, false);
            var sid = WindowsIdentity.GetCurrent().User!; acl.SetOwner(sid);
            acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, AccessControlType.Allow));
            new FileInfo(keyPath).SetAccessControl(acl); File.WriteAllText(keyPath, key + "\n");
            var environment = ChildEnvironment(path);
            foreach (string variable in new[] { "LLAMA_CACHE", "HF_HOME", "XDG_CACHE_HOME", "LOCALAPPDATA", "APPDATA" })
            { string cache = Path.Combine(path, variable); Directory.CreateDirectory(cache); environment[variable] = cache; }
            string[] arguments = ["--model", model, "--host", "127.0.0.1", "--port", port.ToString(), "--api-key-file", keyPath,
                "--offline", "--device", "none", "--gpu-layers", "0", "--ctx-size", "1024", "--threads", "2", "--threads-batch", "2",
                "--predict", "16", "--parallel", "1", "--batch-size", "128", "--ubatch-size", "128", "--timeout", "15",
                "--no-webui", "--no-warmup", "--fit", "off", "--no-context-shift"];
            owned = await new WindowsProcessLauncher().StartAsync(new(runtime, serverDigest, arguments, path, environment));
            using var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };
            var clock = Stopwatch.StartNew(); bool ready = false;
            while (clock.Elapsed < TimeSpan.FromSeconds(30))
            {
                if (owned.WaitForExitAsync().IsCompleted) throw new InvalidOperationException("Contained runtime exited before readiness.");
                try { using var response = await client.GetAsync($"http://127.0.0.1:{port}/health"); ready = response.IsSuccessStatusCode; }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                if (ready) break;
                await Task.Delay(50);
            }
            Check(ready, "Contained runtime readiness deadline.");
            var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(p => p.Port == port).ToArray();
            Check(listeners.Length == 1 && listeners[0].Address.Equals(IPAddress.Loopback), "Unexpected runtime listener binding.");
            using var request = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/props");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var authenticated = await client.SendAsync(request);
            Check(authenticated.IsSuccessStatusCode, "Contained runtime authenticated inspection failed.");
            using var props = JsonDocument.Parse(await authenticated.Content.ReadAsStringAsync());
            Check(props.RootElement.GetProperty("total_slots").GetInt32() == 1, "Unexpected contained runtime slot setting.");
            // No validated graceful-stop protocol exists here. Test the bounded owned-job fallback.
            var stopped = await owned.ShutdownAsync(new(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(5)));
            Check(stopped.Forced, "Runtime fallback was not exercised.");
            Check(!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p => p.Port == port), "Runtime listener remains.");
            Results.Add($"PASS contained pinned runtime loaded/authenticated on IPv4 loopback; forced fallback; pid={owned.Id}; port={port}");
        }
        finally
        {
            try { if (owned is not null) await owned.DisposeAsync(); }
            finally { if (File.Exists(keyPath)) File.Delete(keyPath); key = null; }
        }
    }

    private static async Task<int> Owner(string path, bool suspended)
    {
        SelfHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Exe)));
        var launcher = suspended ? new WindowsProcessLauncher(TimeSpan.FromSeconds(3), LaunchFault.None, id =>
        {
            using var child = Process.GetProcessById(id); _ = child.Handle;
            File.WriteAllText(Path.Combine(path, "owned.identity"), id + "|" + child.StartTime.ToUniversalTime().Ticks);
            Thread.Sleep(10000); // Deliberately killed by controller before resume, within a bound.
        }) : new WindowsProcessLauncher();
        await using var process = await launcher.StartAsync(Request(path, "root"));
        using var root = Process.GetProcessById(process.Id); _ = root.Handle;
        File.WriteAllText(Path.Combine(path, "owned.identity"), process.Id + "|" + root.StartTime.ToUniversalTime().Ticks);
        await Task.Delay(TimeSpan.FromSeconds(10));
        return 0;
    }

    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] is "root" or "leaf" or "sentinel" or "extra") return JobContainmentProbe.Main(args);
        if (args.Length > 0 && args[0] == "arguments")
        {
            File.WriteAllText(Path.Combine(args[1], "arguments.json"), JsonSerializer.Serialize(new
            { arguments = args.Skip(2), parentAbsent = Environment.GetEnvironmentVariable("PARENT_PRIVATE_SENTINEL") is null, childValue = Environment.GetEnvironmentVariable("CHILD_SENTINEL"), workingDirectory = Environment.CurrentDirectory }));
            return 0;
        }
        if (args.Length > 0 && args[0] == "owned-owner") return await Owner(args[1], args[2] == "suspended");
        string repository = Path.GetFullPath(args[0]);
        RunRoot = Path.Combine(repository, "temp", "lifecycle-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(RunRoot);
        string evidence = Path.Combine(repository, "results", "phase2c2-validation"); Directory.CreateDirectory(evidence);
        int code = 0;
        try
        {
            Check(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), "Ordinary user required.");
            SelfHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Exe)));
            if (args.Length > 1 && args[1] == "--release-only") await VerifyHandleRelease();
            else if (args.Length > 1 && args[1] == "--arguments-only") await VerifyArgumentsAndNormalExit();
            else
            {
                await VerifyArgumentsAndNormalExit();
                await VerifyFailures();
                await VerifyTreeAndConcurrentDispose();
                await VerifyOwnerDeath(false); await VerifyOwnerDeath(true);
                await VerifyResources();
                await VerifyRuntime(repository);
                await VerifyHandleRelease();
            }
        }
        catch (Exception error)
        {
            code = 1;
            // Production exceptions are already sanitised; never log arbitrary diagnostic content.
            Results.Add(error is ProcessLifecycleException lifecycle ? $"FAIL stage={lifecycle.Stage}; native={lifecycle.NativeErrorCode}" : $"FAIL {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            Results.Add("synthetic-root=" + RunRoot);
            File.WriteAllLines(Path.Combine(evidence, "results-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + ".txt"), Results);
            foreach (string result in Results) Console.WriteLine(result);
        }
        return code;
    }
}
