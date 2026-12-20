using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using LocalLLMLab.Application.Hardware;
using LocalLLMLab.Core.Hardware;
using LocalLLMLab.Infrastructure.Hardware;

namespace LocalLLMLab.HardwareChecks;

internal static class Program
{
    private static int Checks;
    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); Checks++; }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidDataException) { Check(!error.ToString().Contains("PRIVATE_PATH"), "safe-rejection"); return; }
        throw new InvalidOperationException("Invalid inventory data accepted.");
    }
    private static InventoryEvidence Evidence(InventorySource source = InventorySource.ManagedRuntime, InventoryScope scope = InventoryScope.OsVisibleSystem,
        InventoryIssue issue = InventoryIssue.None, InventoryKind kind = InventoryKind.Configuration) => WindowsHardwareProbe.Evidence(source, scope, kind, issue);
    private static InventoryNumber<int> Count(int value) => new(value, InventoryUnit.Count, Evidence());
    private static InventoryNumber<ulong> Bytes(ulong value, InventoryKind kind = InventoryKind.Configuration) => new(value, InventoryUnit.Bytes, Evidence(kind: kind));
    private static InventoryObservation<string> Text(string value) => new(value, Evidence());
    private static CpuInventory FakeCpu(IEnumerable<CpuFeature>? features = null) => new(Text("test manufacturer"), Text("test CPU"), Text("X64"), Count(4), Count(8), Count(2), Count(2), Count(1), Count(1), features ?? []);
    private static MemoryInventory FakeMemory() => new(Bytes(16UL << 30), Bytes(15UL << 30), Bytes(3UL << 30, InventoryKind.DynamicAvailability), Bytes(7UL << 30, InventoryKind.DynamicAvailability), Bytes(24UL << 30, InventoryKind.DynamicAvailability));
    private sealed class FakeProbe : IHardwareProbe
    {
        internal bool FailMemory { get; set; }
        internal ManualResetEventSlim? BlockCpu { get; set; }
        internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CpuInventory Cpu() { Started.TrySetResult(); BlockCpu?.Wait(); return FakeCpu(); }
        public MemoryInventory Memory() => FailMemory ? throw new UnauthorizedAccessException("PRIVATE_PATH") : FakeMemory();
        public GraphicsInventory Graphics() => new([]);
        public StorageInventory Storage(string root) => new(root, StorageKind.Removable, Text("exFAT"), Bytes(64UL << 30), Bytes(8UL << 30, InventoryKind.DynamicAvailability), InventoryIssue.None);
    }
    private static byte[] Topology(params ulong[] masks)
    {
        byte[] data = new byte[masks.Length * 48];
        for (int i = 0; i < masks.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(i * 48 + 4), 48);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 48 + 30), 1);
            BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(i * 48 + 32), masks[i]);
        }
        return data;
    }
    private static async Task Synthetic()
    {
        Reject(() => new HardwareDiscoveryRequest(Enumerable.Repeat("PRIVATE_PATH", 9), TimeSpan.FromSeconds(1)));
        Reject(() => new HardwareDiscoveryRequest([], TimeSpan.Zero));
        Reject(() => new HardwareDiscoveryRequest([], TimeSpan.FromDays(30)));
        Reject(() => new InventoryNumber<int>(0, InventoryUnit.Count, Evidence(issue: InventoryIssue.NotReported)));
        Reject(() => new InventoryObservation<string>(null, Evidence()));
        Reject(() => new InventoryEvidence(InventoryAvailability.Available, InventorySource.ManagedRuntime, InventoryScope.CurrentProcess, InventoryKind.Configuration, DateTimeOffset.UtcNow, InventoryIssue.ProviderFailure));
        var missing = new InventoryNumber<ulong>(null, InventoryUnit.Bytes, Evidence(issue: InventoryIssue.NotReported));
        Check(missing.Value is null && missing.Evidence.Availability == InventoryAvailability.Unverified, "missing-not-zero");
        var feature = new CpuFeature(CpuInstruction.Avx, new(true, InventoryUnit.Flag, Evidence(InventorySource.Cpuid, InventoryScope.ExecutingProcessor)),
            new(false, InventoryUnit.Flag, Evidence(InventorySource.ManagedIntrinsics, InventoryScope.CurrentProcess)));
        var mutable = new List<CpuFeature> { feature };
        var cpu = FakeCpu(mutable); mutable.Clear();
        Check(cpu.Features.Count == 1 && cpu.Features[0].HardwareAdvertised.Value == true && cpu.Features[0].ProcessAvailable.Value == false, "advertised-versus-process-feature");
        Check(cpu.PhysicalCores.Value == 4 && cpu.SystemLogicalProcessors.Value == 8 && cpu.ProcessLogicalProcessors.Value == 2 && cpu.ProcessAvailabilityLowerThanSystem == true, "topology-versus-process-limits");
        Check(cpu.ExactJobCpuQuotaAvailability == InventoryAvailability.Unverified, "no-invented-quota");
        var parsed = WindowsHardwareProbe.ParseTopology(Topology(3, 4));
        Check(parsed.Physical == 2 && parsed.Logical == 3, "physical-core-topology-not-inferred");
        Reject(() => WindowsHardwareProbe.ParseTopology([]));
        var bad = Topology(3); bad[4] = 0; Reject(() => WindowsHardwareProbe.ParseTopology(bad));
        var truncated = Topology(3)[..40]; Reject(() => WindowsHardwareProbe.ParseTopology(truncated));
        var counts = WindowsHardwareProbe.Count(0, InventorySource.WindowsTopology, InventoryScope.OsVisibleSystem);
        Check(counts.Value is null && counts.Evidence.Issue == InventoryIssue.Malformed, "malformed-count");
        var memory = FakeMemory();
        Check(memory.InstalledPhysicalBytes.Value != memory.OsVisiblePhysicalBytes.Value && memory.AvailablePhysicalBytes.Value != memory.SystemCommitLimitBytes.Value, "memory-meanings-separated");
        Check(memory.AvailablePhysicalBytes.Unit == InventoryUnit.Bytes && memory.AvailablePhysicalBytes.Evidence.Kind == InventoryKind.DynamicAvailability && memory.InstalledPhysicalBytes.Evidence.Kind == InventoryKind.Configuration, "units-and-dynamic-classification");
        var adapters = new List<GraphicsAdapterInventory> { new(Text("test vendor"), Text("test GPU"), Bytes(8UL << 30), Bytes(0), Bytes(4UL << 30), GraphicsKind.Unknown) };
        var graphics = new GraphicsInventory(adapters); adapters.Clear();
        Check(graphics.Adapters.Count == 1 && graphics.ApprovedRuntimeIsCpuOnly && graphics.AccelerationBackendAvailability == InventoryAvailability.Unverified && graphics.Adapters[0].IntegratedDiscreteClassification == InventoryAvailability.Unverified, "gpu-not-inference-or-guessed-classification");
        Reject(() => new GraphicsInventory(Enumerable.Repeat(graphics.Adapters[0], 17)));
        string[] roots = ["PRIVATE_PATH"];
        var request = new HardwareDiscoveryRequest(roots, TimeSpan.FromSeconds(2)); roots[0] = "changed";
        var snapshot = await new WindowsHardwareInventory(new FakeProbe { FailMemory = true }).DiscoverAsync(request);
        Check(snapshot.Cpu.Evidence.Availability == InventoryAvailability.Available && snapshot.Memory.Value is null && snapshot.Memory.Evidence.Issue == InventoryIssue.AccessDenied && snapshot.Graphics.Value is not null, "partial-provider-failure");
        Check(snapshot.Storage[0].SelectedRoot == "PRIVATE_PATH" && snapshot.Storage[0].Kind == StorageKind.Removable && snapshot.Storage[0].WriteAccessVerified == InventoryAvailability.Unverified, "root-snapshot-removable-no-write-claim");
        Check(!snapshot.ToString().Contains("PRIVATE_PATH") && !request.ToString().Contains("PRIVATE_PATH") && !snapshot.Storage[0].ToString().Contains("PRIVATE_PATH"), "safe-formatting");
        Check(snapshot.Environment.AvailableLogicalProcessors == Environment.ProcessorCount && snapshot.StartedUtc.Offset == TimeSpan.Zero && snapshot.Elapsed >= TimeSpan.Zero, "environment-reuse-and-timestamps");
        Check(typeof(HardwareInventorySnapshot).GetProperties().All(p => p.SetMethod is null), "immutable-snapshot");
        using (var preCancelled = new CancellationTokenSource())
        {
            preCancelled.Cancel();
            try { await new WindowsHardwareInventory(new FakeProbe()).DiscoverAsync(request, preCancelled.Token); throw new InvalidOperationException("pre-cancellation-ignored"); }
            catch (OperationCanceledException) { Checks++; }
        }
        using var blocked = new ManualResetEventSlim();
        var provider = new FakeProbe { BlockCpu = blocked };
        var stopwatch = Stopwatch.StartNew();
        var limited = await new WindowsHardwareInventory(provider).DiscoverAsync(new([], TimeSpan.FromMilliseconds(100)));
        Check(limited.Cpu.Value is null && limited.Cpu.Evidence.Issue == InventoryIssue.Timeout && stopwatch.Elapsed < TimeSpan.FromSeconds(2), "bounded-native-read-wait");
        var another = await new WindowsHardwareInventory(new FakeProbe()).DiscoverAsync(new([], TimeSpan.FromSeconds(2)));
        Check(another.Cpu.Evidence.Issue == InventoryIssue.Busy, "pending-worker-does-not-spawn-unbounded");
        blocked.Set();
        // A normal bounded retry waits only for the preceding test worker to release its read slot.
        HardwareInventorySnapshot recovered = another;
        for (int i = 0; i < 50 && recovered.Cpu.Value is null; i++)
        { await Task.Delay(10); recovered = await new WindowsHardwareInventory(new FakeProbe()).DiscoverAsync(new([], TimeSpan.FromSeconds(1))); }
        Check(recovered.Cpu.Value is not null, "completed-worker-releases-slot");
        using var blockCancelled = new ManualResetEventSlim();
        var cancelProvider = new FakeProbe { BlockCpu = blockCancelled };
        using var cancellation = new CancellationTokenSource();
        var pending = new WindowsHardwareInventory(cancelProvider).DiscoverAsync(new([], TimeSpan.FromSeconds(2)), cancellation.Token);
        await cancelProvider.Started.Task;
        cancellation.Cancel();
        try { await pending; throw new InvalidOperationException("in-flight-cancellation-ignored"); }
        catch (OperationCanceledException) { Checks++; }
        finally { blockCancelled.Set(); }
        Console.WriteLine($"PASS synthetic hardware inventory checks: {Checks} assertions.");
    }
    private static async Task Host(string root)
    {
        Check(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), "ordinary-user-smoke");
        var inventory = new WindowsHardwareInventory();
        var snapshot = await inventory.DiscoverAsync(new([root], TimeSpan.FromSeconds(10)));
        Check(snapshot.Cpu.Value is not null && snapshot.Memory.Value is not null && snapshot.Graphics.Value is not null, "host-components-available");
        var cpu = snapshot.Cpu.Value!; var memory = snapshot.Memory.Value!;
        Check(cpu.Model.Value is not null && cpu.PhysicalCores.Value > 0 && cpu.SystemLogicalProcessors.Value >= cpu.PhysicalCores.Value, "host-cpu-observations");
        Check(cpu.ProcessLogicalProcessors.Value == Environment.ProcessorCount && snapshot.Environment.ProcessArchitecture == RuntimeInformation.ProcessArchitecture.ToString(), "independent-managed-process-comparison");
        Check(memory.InstalledPhysicalBytes.Value > 0 && memory.OsVisiblePhysicalBytes.Value > 0 && memory.AvailablePhysicalBytes.Value <= memory.OsVisiblePhysicalBytes.Value, "host-memory-observations");
        Check(HostComparison.GetActiveProcessorCount(0xffff) == cpu.SystemLogicalProcessors.Value, "independent-active-logical-processor-comparison");
        var independentMemory = new HostComparison.Performance { Size = 104 };
        Check(HostComparison.GetPerformanceInfo(ref independentMemory, 104) &&
            checked((ulong)independentMemory.PhysicalTotal * (ulong)independentMemory.PageSize) == memory.OsVisiblePhysicalBytes.Value,
            "independent-os-visible-memory-comparison");
        Check(snapshot.Storage[0].AccessIssue == InventoryIssue.None && snapshot.Storage[0].AvailableToCallerBytes.Value <= snapshot.Storage[0].TotalBytes.Value, "host-selected-root-capacity");
        foreach (string invalid in new[] { @"\\PRIVATE_PATH\share", "//PRIVATE_PATH/share", "relative", root + ":stream" })
        {
            var rejected = new WindowsHardwareProbe().Storage(invalid);
            Check(rejected.AccessIssue == InventoryIssue.UnsupportedPath, "unsafe-storage-root-rejected");
        }
        Console.WriteLine($"OBSERVED OS={snapshot.Environment.OperatingSystem}; version/build={snapshot.WindowsVersionAndBuild.Value}; framework={snapshot.Environment.Framework}; process={snapshot.Environment.ProcessArchitecture}; OS architecture={snapshot.Environment.OperatingSystemArchitecture}.");
        Console.WriteLine($"OBSERVED CPU={cpu.Model.Value}; manufacturer={cpu.Manufacturer.Value}; cores={cpu.PhysicalCores.Value}; system logical={cpu.SystemLogicalProcessors.Value}; process logical={cpu.ProcessLogicalProcessors.Value}; primary-group affinity={cpu.PrimaryGroupAffinityProcessors.Value}; system/process groups={cpu.ActiveProcessorGroups.Value}/{cpu.ProcessProcessorGroups.Value}.");
        Console.WriteLine("OBSERVED CPU features=" + string.Join(", ", cpu.Features.Select(f => $"{f.Instruction}:CPUID={f.HardwareAdvertised.Value},process={f.ProcessAvailable.Value}")));
        Console.WriteLine($"OBSERVED memory bytes: installed={memory.InstalledPhysicalBytes.Value}; OS-visible={memory.OsVisiblePhysicalBytes.Value}; available={memory.AvailablePhysicalBytes.Value}; commit={memory.SystemCommitBytes.Value}; commit limit={memory.SystemCommitLimitBytes.Value}.");
        foreach (var gpu in snapshot.Graphics.Value!.Adapters)
            Console.WriteLine($"OBSERVED graphics={gpu.Name.Value}; manufacturer={gpu.Manufacturer.Value}; dedicated video bytes={gpu.DedicatedVideoBytes.Value}; shared-system maximum bytes={gpu.SharedSystemBytes.Value}; kind={gpu.Kind}; acceleration=unverified/CPU-only runtime.");
        var disk = snapshot.Storage[0];
        Console.WriteLine($"OBSERVED selected storage: kind={disk.Kind}; filesystem={disk.FileSystem.Value}; total bytes={disk.TotalBytes.Value}; caller-available bytes={disk.AvailableToCallerBytes.Value}; write access=unverified.");
        Console.WriteLine($"PASS host inventory completed in {snapshot.Elapsed.TotalMilliseconds:F1} ms; no inference or file writes by discovery.");
    }
    private static class HostComparison
    {
        [DllImport("kernel32.dll")] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint GetActiveProcessorCount(ushort group);
        [DllImport("psapi.dll")] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetPerformanceInfo(ref Performance info, uint size);
        [StructLayout(LayoutKind.Explicit, Size = 104)] internal struct Performance
        {
            [FieldOffset(0)] internal uint Size;
            [FieldOffset(32)] internal nuint PhysicalTotal;
            [FieldOffset(80)] internal nuint PageSize;
        }
    }
    public static async Task<int> Main(string[] args)
    {
        try
        {
            await Synthetic();
            if (args.Contains("--host")) await Host(Path.GetFullPath(args[0]));
            Console.WriteLine($"PASS hardware inventory assertions: {Checks}.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error is InvalidOperationException ? "FAIL " + error.Message : "FAIL exception type=" + error.GetType().Name);
            return 1;
        }
    }
}
