using System.Diagnostics;
using System.Runtime.InteropServices;
using LocalLLMLab.Application.Hardware;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Hardware;

namespace LocalLLMLab.Infrastructure.Hardware;

public sealed class WindowsHardwareInventory : IHardwareInventory
{
    // One pending native read per component/root index, across service instances. Timed-out native
    // calls cannot safely be killed; retaining their slot prevents unbounded abandoned worker growth.
    private static readonly SemaphoreSlim[] Slots = Enumerable.Range(0, 11).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly IHardwareProbe _probe;
    public WindowsHardwareInventory() : this(new WindowsHardwareProbe()) { }
    internal WindowsHardwareInventory(IHardwareProbe probe) { _probe = probe; }

    public async Task<HardwareInventorySnapshot> DiscoverAsync(HardwareDiscoveryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset started = DateTimeOffset.UtcNow;
        long timer = Stopwatch.GetTimestamp();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(request.Timeout);
        var environment = new ExecutionEnvironmentSnapshot(RuntimeInformation.OSDescription, RuntimeInformation.FrameworkDescription,
            RuntimeInformation.ProcessArchitecture.ToString(), RuntimeInformation.OSArchitecture.ToString(), Environment.ProcessorCount);
        var version = OperatingSystem.IsWindows() ? WindowsHardwareProbe.Text(Environment.OSVersion.Version.ToString(), InventorySource.ManagedRuntime, InventoryScope.OsVisibleSystem)
            : new InventoryObservation<string>(null, WindowsHardwareProbe.Evidence(InventorySource.ManagedRuntime, InventoryScope.OsVisibleSystem,
                issue: InventoryIssue.UnsupportedPlatform, availability: InventoryAvailability.Unsupported));
        var cpu = ObserveAsync(0, _probe.Cpu, deadline.Token);
        var memory = ObserveAsync(1, _probe.Memory, deadline.Token);
        var graphics = ObserveAsync(2, _probe.Graphics, deadline.Token);
        var disks = request.ArtifactRoots.Select((root, index) => ObserveAsync(index + 3, () => _probe.Storage(root), deadline.Token)).ToArray();
        await Task.WhenAll(new Task[] { cpu, memory, graphics }.Concat(disks)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var storage = disks.Select((task, index) => task.Result.Value ?? WindowsHardwareProbe.MissingStorage(request.ArtifactRoots[index], task.Result.Evidence.Issue)).ToArray();
        return new(started, DateTimeOffset.UtcNow, Stopwatch.GetElapsedTime(timer), environment, version,
            await cpu.ConfigureAwait(false), await memory.ConfigureAwait(false), await graphics.ConfigureAwait(false), storage);
    }

    private static async Task<InventoryObservation<T>> ObserveAsync<T>(int slot, Func<T> read, CancellationToken deadline) where T : class
    {
        InventoryObservation<T> Missing(InventoryIssue issue, InventoryAvailability availability = InventoryAvailability.Failed) =>
            new(null, WindowsHardwareProbe.Evidence(InventorySource.Composite, InventoryScope.OsVisibleSystem, issue: issue, availability: availability));
        if (deadline.IsCancellationRequested) return Missing(InventoryIssue.Timeout);
        if (!Slots[slot].Wait(0)) return Missing(InventoryIssue.Busy);
        var worker = Task.Run(() =>
        {
            try
            {
                if (deadline.IsCancellationRequested) return Missing(InventoryIssue.Timeout);
                return new InventoryObservation<T>(read(), WindowsHardwareProbe.Evidence(InventorySource.Composite, InventoryScope.OsVisibleSystem));
            }
            catch (PlatformNotSupportedException) { return Missing(InventoryIssue.UnsupportedPlatform, InventoryAvailability.Unsupported); }
            catch (DllNotFoundException) { return Missing(InventoryIssue.MissingProvider, InventoryAvailability.Unavailable); }
            catch (EntryPointNotFoundException) { return Missing(InventoryIssue.MissingProvider, InventoryAvailability.Unavailable); }
            catch (UnauthorizedAccessException) { return Missing(InventoryIssue.AccessDenied); }
            catch (InvalidDataException) { return Missing(InventoryIssue.Malformed); }
            catch (Exception) { return Missing(InventoryIssue.ProviderFailure); }
            finally { Slots[slot].Release(); }
        });
        try { return await worker.WaitAsync(deadline).ConfigureAwait(false); }
        catch (OperationCanceledException) { return Missing(InventoryIssue.Timeout); }
    }
}
