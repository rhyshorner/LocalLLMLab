using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using Microsoft.Win32;
using LocalLLMLab.Core.Hardware;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Hardware;

internal interface IHardwareProbe
{
    CpuInventory Cpu();
    MemoryInventory Memory();
    GraphicsInventory Graphics();
    StorageInventory Storage(string root);
}

internal sealed class WindowsHardwareProbe : IHardwareProbe
{
    internal static InventoryEvidence Evidence(InventorySource source, InventoryScope scope, InventoryKind kind = InventoryKind.Configuration,
        InventoryIssue issue = InventoryIssue.None, InventoryAvailability? availability = null) =>
        new(availability ?? (issue switch
        {
            InventoryIssue.None => InventoryAvailability.Available,
            InventoryIssue.UnsupportedPath or InventoryIssue.UnsupportedPlatform => InventoryAvailability.Unsupported,
            InventoryIssue.NotReported => InventoryAvailability.Unverified,
            InventoryIssue.MissingProvider or InventoryIssue.PathUnavailable => InventoryAvailability.Unavailable,
            _ => InventoryAvailability.Failed
        }), source, scope, kind, DateTimeOffset.UtcNow, issue);
    internal static InventoryObservation<string> Text(string? text, InventorySource source, InventoryScope scope)
    {
        string? value = text?.Trim();
        var issue = string.IsNullOrEmpty(value) ? InventoryIssue.NotReported : value.Length > 256 || value.Any(char.IsControl) ? InventoryIssue.Malformed : InventoryIssue.None;
        return new(issue == InventoryIssue.None ? value : null, Evidence(source, scope, issue: issue));
    }
    internal static InventoryNumber<int> Count(int? value, InventorySource source, InventoryScope scope, InventoryIssue missing = InventoryIssue.NotReported) =>
        new(value > 0 ? value : null, InventoryUnit.Count, Evidence(source, scope, issue: value > 0 ? InventoryIssue.None : value is null ? missing : InventoryIssue.Malformed));
    internal static InventoryNumber<ulong> Bytes(ulong? value, InventorySource source, InventoryScope scope, InventoryKind kind,
        InventoryIssue missing = InventoryIssue.NotReported) => new(value, InventoryUnit.Bytes, Evidence(source, scope, kind, value.HasValue ? InventoryIssue.None : missing));
    private static void Windows()
    { if (!OperatingSystem.IsWindows() || IntPtr.Size != 8) throw new PlatformNotSupportedException("Windows 64-bit inventory is required."); }

    public CpuInventory Cpu()
    {
        Windows();
        string? manufacturer = null, model = null;
        InventoryIssue registryIssue = InventoryIssue.NotReported;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", writable: false);
            manufacturer = key?.GetValue("VendorIdentifier") as string;
            model = key?.GetValue("ProcessorNameString") as string;
        }
        catch (UnauthorizedAccessException) { registryIssue = InventoryIssue.AccessDenied; }
        catch (System.Security.SecurityException) { registryIssue = InventoryIssue.AccessDenied; }
        catch (IOException) { registryIssue = InventoryIssue.ProviderFailure; }
        var maker = manufacturer is null ? new InventoryObservation<string>(null, Evidence(InventorySource.WindowsRegistry, InventoryScope.PrimaryProcessor, issue: registryIssue))
            : Text(manufacturer, InventorySource.WindowsRegistry, InventoryScope.PrimaryProcessor);
        var name = model is null ? new InventoryObservation<string>(null, Evidence(InventorySource.WindowsRegistry, InventoryScope.PrimaryProcessor, issue: registryIssue))
            : Text(model, InventorySource.WindowsRegistry, InventoryScope.PrimaryProcessor);
        int? cores = null, logical = null;
        InventoryIssue topologyIssue = InventoryIssue.NotReported;
        try { (cores, logical) = Topology(); }
        catch (InvalidDataException) { topologyIssue = InventoryIssue.Malformed; }
        catch (System.ComponentModel.Win32Exception) { topologyIssue = InventoryIssue.ProviderFailure; }
        bool affinityRead = Native.GetProcessAffinityMask(Native.GetCurrentProcess(), out nuint mask, out _);
        // A successful zero mask can mean the process spans processor groups, not zero usable CPUs.
        int? affinity = affinityRead && mask != 0 ? BitOperations.PopCount((ulong)mask) : null;
        ushort groups = 64;
        ushort[] processGroups = new ushort[64];
        int? processGroupCount = Native.GetProcessGroupAffinity(Native.GetCurrentProcess(), ref groups, processGroups) ? groups : null;
        int activeGroups = Native.GetActiveProcessorGroupCount();
        var features = new List<CpuFeature>();
        foreach (var instruction in Enum.GetValues<CpuInstruction>())
        {
            bool? hardware = null;
            if (X86Base.IsSupported)
            {
                var leaf1 = X86Base.CpuId(1, 0);
                var max = X86Base.CpuId(0, 0).Eax;
                var leaf7 = max >= 7 ? X86Base.CpuId(7, 0) : (Eax: 0, Ebx: 0, Ecx: 0, Edx: 0);
                hardware = instruction switch
                {
                    CpuInstruction.Sse2 => (leaf1.Edx & 1 << 26) != 0,
                    CpuInstruction.Sse42 => (leaf1.Ecx & 1 << 20) != 0,
                    CpuInstruction.Avx => (leaf1.Ecx & 1 << 28) != 0,
                    CpuInstruction.Avx2 => (leaf7.Ebx & 1 << 5) != 0,
                    CpuInstruction.Fma => (leaf1.Ecx & 1 << 12) != 0,
                    CpuInstruction.Bmi2 => (leaf7.Ebx & 1 << 8) != 0,
                    CpuInstruction.Avx512F => (leaf7.Ebx & 1 << 16) != 0,
                    _ => false
                };
            }
            bool available = instruction switch
            {
                CpuInstruction.Sse2 => Sse2.IsSupported, CpuInstruction.Sse42 => Sse42.IsSupported,
                CpuInstruction.Avx => Avx.IsSupported, CpuInstruction.Avx2 => Avx2.IsSupported,
                CpuInstruction.Fma => Fma.IsSupported, CpuInstruction.Bmi2 => Bmi2.IsSupported, CpuInstruction.Avx512F => Avx512F.IsSupported,
                _ => false
            };
            features.Add(new(instruction, new(hardware, InventoryUnit.Flag,
                Evidence(InventorySource.Cpuid, InventoryScope.ExecutingProcessor, issue: hardware.HasValue ? InventoryIssue.None : InventoryIssue.UnsupportedPlatform,
                    availability: hardware.HasValue ? InventoryAvailability.Available : InventoryAvailability.Unsupported)),
                new(available, InventoryUnit.Flag, Evidence(InventorySource.ManagedIntrinsics, InventoryScope.CurrentProcess))));
        }
        return new(maker, name, Text(RuntimeInformation.OSArchitecture.ToString(), InventorySource.ManagedRuntime, InventoryScope.OsVisibleSystem),
            Count(cores, InventorySource.WindowsTopology, InventoryScope.OsVisibleSystem, topologyIssue),
            Count(logical, InventorySource.WindowsTopology, InventoryScope.OsVisibleSystem, topologyIssue),
            Count(Environment.ProcessorCount, InventorySource.ManagedRuntime, InventoryScope.CurrentProcess),
            Count(affinity, InventorySource.WindowsTopology, InventoryScope.CurrentProcess, affinityRead ? InventoryIssue.NotReported : InventoryIssue.ProviderFailure),
            Count(activeGroups, InventorySource.WindowsTopology, InventoryScope.OsVisibleSystem),
            Count(processGroupCount, InventorySource.WindowsTopology, InventoryScope.CurrentProcess, InventoryIssue.ProviderFailure), features);
    }

    private static (int Physical, int Logical) Topology()
    {
        uint length = 0;
        Native.GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref length);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (length is 0 or > 1024 * 1024) throw new InvalidDataException("Invalid topology size.");
            IntPtr buffer = Marshal.AllocHGlobal((int)length);
            try
            {
                uint allocated = length;
                if (!Native.GetLogicalProcessorInformationEx(0, buffer, ref length))
                {
                    if (length > allocated) continue;
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                }
                if (length > allocated) throw new InvalidDataException("Invalid topology size.");
                byte[] bytes = new byte[length]; Marshal.Copy(buffer, bytes, 0, (int)length);
                return ParseTopology(bytes);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new InvalidDataException("Topology changed during collection.");
    }
    internal static (int Physical, int Logical) ParseTopology(ReadOnlySpan<byte> data)
    {
        int cores = 0, logical = 0, offset = 0;
        while (offset < data.Length)
        {
            if (data.Length - offset < 32) throw new InvalidDataException("Malformed topology.");
            int relation = BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]);
            int groupCount = BinaryPrimitives.ReadUInt16LittleEndian(data[(offset + 30)..]);
            if (relation != 0 || size > data.Length - offset || size < 32 || groupCount is < 1 or > 64 || 32 + groupCount * 16 > size)
                throw new InvalidDataException("Malformed topology.");
            for (int group = 0; group < groupCount; group++)
                logical = checked(logical + BitOperations.PopCount(BinaryPrimitives.ReadUInt64LittleEndian(data[(offset + 32 + group * 16)..])));
            cores++; offset += (int)size;
        }
        if (cores <= 0 || logical < cores) throw new InvalidDataException("Malformed topology.");
        return (cores, logical);
    }

    public MemoryInventory Memory()
    {
        Windows();
        ulong? installed = null, visible = null, available = null, committed = null, commitLimit = null;
        InventoryIssue installedIssue = InventoryIssue.ProviderFailure, visibleIssue = InventoryIssue.ProviderFailure,
            availableIssue = InventoryIssue.ProviderFailure, commitIssue = InventoryIssue.ProviderFailure;
        if (Native.GetPhysicallyInstalledSystemMemory(out ulong kb))
        { if (kb > 0 && kb <= ulong.MaxValue / 1024) installed = kb * 1024; else installedIssue = InventoryIssue.Malformed; }
        var status = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        if (Native.GlobalMemoryStatusEx(ref status))
        {
            visibleIssue = availableIssue = InventoryIssue.Malformed;
            if (status.TotalPhysical > 0)
            {
                visible = status.TotalPhysical;
                if (status.AvailablePhysical <= status.TotalPhysical) available = status.AvailablePhysical;
            }
        }
        var performance = new Native.PerformanceInfo { Size = (uint)Marshal.SizeOf<Native.PerformanceInfo>() };
        if (Native.GetPerformanceInfo(ref performance, performance.Size))
        {
            commitIssue = InventoryIssue.Malformed;
            if (performance.PageSize > 0 && performance.CommitTotal <= performance.CommitLimit)
            {
                try { committed = checked((ulong)performance.CommitTotal * (ulong)performance.PageSize); commitLimit = checked((ulong)performance.CommitLimit * (ulong)performance.PageSize); }
                catch (OverflowException) { committed = null; commitLimit = null; }
            }
        }
        return new(Bytes(installed, InventorySource.WindowsFirmwareMemory, InventoryScope.FirmwareReported, InventoryKind.Configuration, installedIssue),
            Bytes(visible, InventorySource.WindowsMemoryStatus, InventoryScope.OsVisibleSystem, InventoryKind.Configuration, visibleIssue),
            Bytes(available, InventorySource.WindowsMemoryStatus, InventoryScope.OsVisibleSystem, InventoryKind.DynamicAvailability, availableIssue),
            Bytes(committed, InventorySource.WindowsPerformanceInfo, InventoryScope.OsVisibleSystem, InventoryKind.DynamicAvailability, commitIssue),
            Bytes(commitLimit, InventorySource.WindowsPerformanceInfo, InventoryScope.OsVisibleSystem, InventoryKind.DynamicAvailability, commitIssue));
    }

    public GraphicsInventory Graphics()
    {
        Windows();
        IntPtr factory = IntPtr.Zero;
        var adapters = new List<GraphicsAdapterInventory>();
        try
        {
            Guid iid = new("770aae78-f26f-4dba-a829-253c83d1b387");
            Marshal.ThrowExceptionForHR(Native.CreateDXGIFactory1(ref iid, out factory));
            var enumerate = Native.Method<Native.EnumAdapters>(factory, 12);
            for (uint index = 0; index < 17; index++)
            {
                int result = enumerate(factory, index, out IntPtr adapter);
                if (result == unchecked((int)0x887a0002)) break;
                Marshal.ThrowExceptionForHR(result);
                try
                {
                    if (index == 16) throw new InvalidDataException("Graphics adapter collection exceeds the supported bound.");
                    Marshal.ThrowExceptionForHR(Native.Method<Native.GetDesc>(adapter, 10)(adapter, out var description));
                    string? vendor = description.Vendor switch { 0x8086 => "Intel", 0x10de => "NVIDIA", 0x1002 or 0x1022 => "AMD", 0x1414 => "Microsoft", 0x5143 => "Qualcomm", _ => null };
                    adapters.Add(new(Text(vendor, InventorySource.Dxgi, InventoryScope.GraphicsAdapter), Text(description.Description, InventorySource.Dxgi, InventoryScope.GraphicsAdapter),
                        Bytes((ulong)description.DedicatedVideo, InventorySource.Dxgi, InventoryScope.GraphicsAdapter, InventoryKind.Configuration),
                        Bytes((ulong)description.DedicatedSystem, InventorySource.Dxgi, InventoryScope.GraphicsAdapter, InventoryKind.Configuration),
                        Bytes((ulong)description.SharedSystem, InventorySource.Dxgi, InventoryScope.GraphicsAdapter, InventoryKind.Configuration),
                        (description.Flags & 2) != 0 ? GraphicsKind.Software : GraphicsKind.Unknown));
                }
                finally { if (adapter != IntPtr.Zero) Marshal.Release(adapter); }
            }
            return new(adapters);
        }
        finally { if (factory != IntPtr.Zero) Marshal.Release(factory); }
    }

    public StorageInventory Storage(string root)
    {
        Windows();
        StorageKind kind = StorageKind.Unavailable;
        InventoryIssue issue;
        try
        {
            // Reject network/device/relative paths before any existence/provider query.
            if (!Path.IsPathFullyQualified(root) || root.StartsWith(@"\\", StringComparison.Ordinal) || root.StartsWith("//", StringComparison.Ordinal) || root.IndexOf(':', 2) >= 0 || root.Any(char.IsControl))
                return MissingStorage(root, InventoryIssue.UnsupportedPath, StorageKind.Unsupported);
            string full = Path.GetFullPath(root);
            if (full.Split(['\\', '/']).Any(part => part.EndsWith(' ') || part.EndsWith('.')))
                return MissingStorage(root, InventoryIssue.UnsupportedPath, StorageKind.Unsupported);
            var drive = new DriveInfo(Path.GetPathRoot(full)!);
            kind = drive.DriveType switch { DriveType.Fixed => StorageKind.LocalFixed, DriveType.Removable => StorageKind.Removable, DriveType.Ram => StorageKind.RamDisk, _ => StorageKind.Unsupported };
            if (kind == StorageKind.Unsupported) return MissingStorage(root, InventoryIssue.UnsupportedPath, kind);
            full = WindowsProcessLauncher.ValidatePath(full, true); // Existing absolute/existence/ancestor-reparse rules.
            string format = drive.DriveFormat;
            if (!Native.GetDiskFreeSpaceEx(full, out ulong callerAvailable, out ulong total, out _))
                return MissingStorage(root, Marshal.GetLastWin32Error() == 5 ? InventoryIssue.AccessDenied : InventoryIssue.ProviderFailure, kind);
            if (total == 0 || callerAvailable > total) return MissingStorage(root, InventoryIssue.Malformed, kind);
            return new(full, kind, Text(format, InventorySource.WindowsVolume, InventoryScope.SelectedVolume),
                Bytes(total, InventorySource.WindowsVolume, InventoryScope.SelectedVolume, InventoryKind.Configuration),
                Bytes(callerAvailable, InventorySource.WindowsVolume, InventoryScope.SelectedVolume, InventoryKind.DynamicAvailability), InventoryIssue.None);
        }
        catch (UnauthorizedAccessException) { issue = InventoryIssue.AccessDenied; }
        catch (LocalLLMLab.Application.Processes.ProcessLifecycleException e) { issue = e.Stage == "reparse-path" ? InventoryIssue.UnsupportedPath : InventoryIssue.PathUnavailable; }
        catch (ArgumentException) { issue = InventoryIssue.UnsupportedPath; }
        catch (IOException) { issue = InventoryIssue.PathUnavailable; }
        return MissingStorage(root, issue, kind);
    }
    internal static StorageInventory MissingStorage(string root, InventoryIssue issue, StorageKind kind = StorageKind.Unavailable) => new(root, kind,
        new(null, Evidence(InventorySource.WindowsVolume, InventoryScope.SelectedVolume, issue: issue)),
        Bytes(null, InventorySource.WindowsVolume, InventoryScope.SelectedVolume, InventoryKind.Configuration, issue),
        Bytes(null, InventorySource.WindowsVolume, InventoryScope.SelectedVolume, InventoryKind.DynamicAvailability, issue), issue);
}
