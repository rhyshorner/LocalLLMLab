using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Hardware;

namespace LocalLLMLab.Application.Hardware;

public sealed class HardwareDiscoveryRequest
{
    public HardwareDiscoveryRequest(IEnumerable<string> artifactRoots, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(artifactRoots);
        var copy = artifactRoots.Take(9).ToArray();
        if (copy.Length > 8 || copy.Any(r => string.IsNullOrWhiteSpace(r) || r.Length > 32767) || timeout <= TimeSpan.Zero || timeout.TotalMilliseconds > int.MaxValue)
            throw new ArgumentException("Explicit bounded artifact roots and a supported deadline are required.");
        ArtifactRoots = Array.AsReadOnly(copy); Timeout = timeout;
    }
    public IReadOnlyList<string> ArtifactRoots { get; }
    public TimeSpan Timeout { get; }
    public override string ToString() => "Hardware discovery request (private selected roots).";
}

public sealed class HardwareInventorySnapshot
{
    public HardwareInventorySnapshot(DateTimeOffset startedUtc, DateTimeOffset completedUtc, TimeSpan elapsed, ExecutionEnvironmentSnapshot environment,
        InventoryObservation<string> windowsVersion, InventoryObservation<CpuInventory> cpu, InventoryObservation<MemoryInventory> memory,
        InventoryObservation<GraphicsInventory> graphics, IEnumerable<StorageInventory> storage)
    {
        if (startedUtc.Offset != TimeSpan.Zero || completedUtc.Offset != TimeSpan.Zero || elapsed < TimeSpan.Zero) throw new ArgumentException("Invalid inventory timestamp.");
        StartedUtc = startedUtc; CompletedUtc = completedUtc; Elapsed = elapsed; Environment = environment;
        WindowsVersionAndBuild = windowsVersion; Cpu = cpu; Memory = memory; Graphics = graphics;
        var copy = storage.Take(9).ToArray();
        if (copy.Length > 8 || copy.Any(s => s is null)) throw new ArgumentException("Invalid selected storage collection.");
        Storage = Array.AsReadOnly(copy);
    }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset CompletedUtc { get; }
    public TimeSpan Elapsed { get; }
    /// <summary>Reuse of the lightweight Phase 3E process environment; no implicit hardware probe is added to generation.</summary>
    public ExecutionEnvironmentSnapshot Environment { get; }
    public InventoryObservation<string> WindowsVersionAndBuild { get; }
    public InventoryObservation<CpuInventory> Cpu { get; }
    public InventoryObservation<MemoryInventory> Memory { get; }
    public InventoryObservation<GraphicsInventory> Graphics { get; }
    public IReadOnlyList<StorageInventory> Storage { get; }
    public bool WindowsX64Process => Environment.OperatingSystem.StartsWith("Microsoft Windows", StringComparison.OrdinalIgnoreCase) && Environment.ProcessArchitecture == "X64";
    public override string ToString() => "Hardware inventory snapshot (private selected storage).";
}

public interface IHardwareInventory
{
    /// <summary>Explicit read-only snapshot. Caller cancellation throws; deadline/provider failures yield partial unavailable observations.
    /// No polling, elevation, persistence, provisioning or inference backend activation.</summary>
    Task<HardwareInventorySnapshot> DiscoverAsync(HardwareDiscoveryRequest request, CancellationToken cancellationToken = default);
}
