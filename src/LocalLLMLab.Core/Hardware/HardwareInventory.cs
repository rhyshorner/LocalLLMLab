namespace LocalLLMLab.Core.Hardware;

public enum InventoryAvailability { Available, Unavailable, Unsupported, Unverified, Failed }
public enum InventoryIssue { None, NotReported, UnsupportedPlatform, MissingProvider, AccessDenied, Malformed, Timeout, Busy, UnsupportedPath, PathUnavailable, ProviderFailure }
public enum InventorySource { ManagedRuntime, WindowsRegistry, WindowsTopology, Cpuid, ManagedIntrinsics, WindowsMemoryStatus, WindowsFirmwareMemory, WindowsPerformanceInfo, Dxgi, WindowsVolume, Derived, Composite }
public enum InventoryScope { CurrentProcess, OsVisibleSystem, FirmwareReported, PrimaryProcessor, ExecutingProcessor, GraphicsAdapter, SelectedVolume }
public enum InventoryKind { Configuration, DynamicAvailability }
public enum InventoryUnit { Count, Bytes, Flag }

public sealed class InventoryEvidence
{
    public InventoryEvidence(InventoryAvailability availability, InventorySource source, InventoryScope scope, InventoryKind kind,
        DateTimeOffset observedUtc, InventoryIssue issue = InventoryIssue.None)
    {
        if (!Enum.IsDefined(availability) || !Enum.IsDefined(source) || !Enum.IsDefined(scope) || !Enum.IsDefined(kind) || !Enum.IsDefined(issue) ||
            observedUtc.Offset != TimeSpan.Zero || (availability == InventoryAvailability.Available) != (issue == InventoryIssue.None))
            throw new ArgumentException("Invalid inventory evidence classification.");
        Availability = availability; Source = source; Scope = scope; Kind = kind; ObservedUtc = observedUtc; Issue = issue;
    }
    public InventoryAvailability Availability { get; }
    public InventorySource Source { get; }
    public InventoryScope Scope { get; }
    public InventoryKind Kind { get; }
    public DateTimeOffset ObservedUtc { get; }
    public InventoryIssue Issue { get; }
}

public sealed class InventoryNumber<T> where T : struct
{
    public InventoryNumber(T? value, InventoryUnit unit, InventoryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (!Enum.IsDefined(unit) || value.HasValue != (evidence.Availability == InventoryAvailability.Available))
            throw new ArgumentException("Inventory value and availability disagree.");
        Value = value; Unit = unit; Evidence = evidence;
    }
    public T? Value { get; }
    public InventoryUnit Unit { get; }
    public InventoryEvidence Evidence { get; }
}

public sealed class InventoryObservation<T> where T : class
{
    public InventoryObservation(T? value, InventoryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if ((value is not null) != (evidence.Availability == InventoryAvailability.Available))
            throw new ArgumentException("Inventory value and availability disagree.");
        Value = value; Evidence = evidence;
    }
    public T? Value { get; }
    public InventoryEvidence Evidence { get; }
    public override string ToString() => $"Inventory observation ({Evidence.Availability}).";
}

public enum CpuInstruction { Sse2, Sse42, Avx, Avx2, Fma, Bmi2, Avx512F }
public sealed class CpuFeature(CpuInstruction instruction, InventoryNumber<bool> hardwareAdvertised, InventoryNumber<bool> processAvailable)
{
    public CpuInstruction Instruction { get; } = Enum.IsDefined(instruction) ? instruction : throw new ArgumentOutOfRangeException(nameof(instruction));
    public InventoryNumber<bool> HardwareAdvertised { get; } = hardwareAdvertised ?? throw new ArgumentNullException(nameof(hardwareAdvertised));
    public InventoryNumber<bool> ProcessAvailable { get; } = processAvailable ?? throw new ArgumentNullException(nameof(processAvailable));
}

public sealed class CpuInventory
{
    public CpuInventory(InventoryObservation<string> manufacturer, InventoryObservation<string> model, InventoryObservation<string> architecture,
        InventoryNumber<int> physicalCores, InventoryNumber<int> systemLogicalProcessors, InventoryNumber<int> processLogicalProcessors,
        InventoryNumber<int> primaryGroupAffinityProcessors, InventoryNumber<int> activeProcessorGroups, InventoryNumber<int> processProcessorGroups,
        IEnumerable<CpuFeature> features)
    {
        Manufacturer = manufacturer; Model = model; Architecture = architecture; PhysicalCores = physicalCores;
        SystemLogicalProcessors = systemLogicalProcessors; ProcessLogicalProcessors = processLogicalProcessors;
        PrimaryGroupAffinityProcessors = primaryGroupAffinityProcessors; ActiveProcessorGroups = activeProcessorGroups; ProcessProcessorGroups = processProcessorGroups;
        var copy = features.Take(8).ToArray();
        if (copy.Length > 7 || copy.Any(f => f is null) || copy.Select(f => f.Instruction).Distinct().Count() != copy.Length)
            throw new ArgumentException("Invalid CPU feature collection.");
        Features = Array.AsReadOnly(copy);
    }
    public InventoryObservation<string> Manufacturer { get; }
    public InventoryObservation<string> Model { get; }
    public InventoryObservation<string> Architecture { get; }
    public InventoryNumber<int> PhysicalCores { get; }
    public InventoryNumber<int> SystemLogicalProcessors { get; }
    public InventoryNumber<int> ProcessLogicalProcessors { get; }
    /// <summary>Primary processor-group mask only; not an all-groups quota measurement.</summary>
    public InventoryNumber<int> PrimaryGroupAffinityProcessors { get; }
    public InventoryNumber<int> ActiveProcessorGroups { get; }
    public InventoryNumber<int> ProcessProcessorGroups { get; }
    public IReadOnlyList<CpuFeature> Features { get; }
    public bool? ProcessAvailabilityLowerThanSystem => ProcessLogicalProcessors.Value is int p && SystemLogicalProcessors.Value is int s ? p < s : null;
    public InventoryAvailability ExactJobCpuQuotaAvailability => InventoryAvailability.Unverified;
}

public sealed class MemoryInventory(InventoryNumber<ulong> installedPhysicalBytes, InventoryNumber<ulong> osVisiblePhysicalBytes,
    InventoryNumber<ulong> availablePhysicalBytes, InventoryNumber<ulong> systemCommitBytes, InventoryNumber<ulong> systemCommitLimitBytes)
{
    public InventoryNumber<ulong> InstalledPhysicalBytes { get; } = installedPhysicalBytes;
    public InventoryNumber<ulong> OsVisiblePhysicalBytes { get; } = osVisiblePhysicalBytes;
    public InventoryNumber<ulong> AvailablePhysicalBytes { get; } = availablePhysicalBytes;
    public InventoryNumber<ulong> SystemCommitBytes { get; } = systemCommitBytes;
    public InventoryNumber<ulong> SystemCommitLimitBytes { get; } = systemCommitLimitBytes;
}

public enum GraphicsKind { Unknown, Integrated, Discrete, Software }
public sealed class GraphicsAdapterInventory(InventoryObservation<string> manufacturer, InventoryObservation<string> name,
    InventoryNumber<ulong> dedicatedVideoBytes, InventoryNumber<ulong> dedicatedSystemBytes, InventoryNumber<ulong> sharedSystemBytes, GraphicsKind kind)
{
    public InventoryObservation<string> Manufacturer { get; } = manufacturer;
    public InventoryObservation<string> Name { get; } = name;
    public InventoryNumber<ulong> DedicatedVideoBytes { get; } = dedicatedVideoBytes;
    public InventoryNumber<ulong> DedicatedSystemBytes { get; } = dedicatedSystemBytes;
    /// <summary>DXGI shared-system-memory maximum, not free VRAM or a model budget.</summary>
    public InventoryNumber<ulong> SharedSystemBytes { get; } = sharedSystemBytes;
    public GraphicsKind Kind { get; } = kind;
    public InventoryAvailability IntegratedDiscreteClassification => Kind is GraphicsKind.Integrated or GraphicsKind.Discrete ? InventoryAvailability.Available : InventoryAvailability.Unverified;
}

public sealed class GraphicsInventory
{
    public GraphicsInventory(IEnumerable<GraphicsAdapterInventory> adapters)
    {
        var copy = adapters.Take(17).ToArray();
        if (copy.Length > 16 || copy.Any(a => a is null)) throw new ArgumentException("Graphics adapter collection exceeds the supported bound.");
        Adapters = Array.AsReadOnly(copy);
    }
    public IReadOnlyList<GraphicsAdapterInventory> Adapters { get; }
    public bool ApprovedRuntimeIsCpuOnly => true;
    public InventoryAvailability AccelerationBackendAvailability => InventoryAvailability.Unverified;
}

public enum StorageKind { LocalFixed, Removable, RamDisk, Unsupported, Unavailable }
public sealed class StorageInventory(string selectedRoot, StorageKind kind, InventoryObservation<string> fileSystem,
    InventoryNumber<ulong> totalBytes, InventoryNumber<ulong> availableToCallerBytes, InventoryIssue accessIssue)
{
    public string SelectedRoot { get; } = selectedRoot;
    public StorageKind Kind { get; } = kind;
    public InventoryObservation<string> FileSystem { get; } = fileSystem;
    public InventoryNumber<ulong> TotalBytes { get; } = totalBytes;
    public InventoryNumber<ulong> AvailableToCallerBytes { get; } = availableToCallerBytes;
    public InventoryIssue AccessIssue { get; } = accessIssue;
    public InventoryAvailability WriteAccessVerified => InventoryAvailability.Unverified;
    public override string ToString() => $"Selected storage inventory ({Kind}, {AccessIssue}).";
}
