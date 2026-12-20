using System.Runtime.InteropServices;

namespace LocalLLMLab.Infrastructure.Hardware;

internal static class Native
{
    [DllImport("kernel32.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref uint length);
    [DllImport("kernel32.dll")] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] internal static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetProcessAffinityMask(IntPtr process, out nuint processMask, out nuint systemMask);
    [DllImport("kernel32.dll")] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] internal static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetProcessGroupAffinity(IntPtr process, ref ushort groupCount, [Out] ushort[] groups);
    [DllImport("kernel32.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);
    [DllImport("kernel32.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("psapi.dll", SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetPerformanceInfo(ref PerformanceInfo info, uint size);
    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetDiskFreeSpaceEx(string directory, out ulong availableToCaller, out ulong total, out ulong free);
    [DllImport("dxgi.dll")] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] internal static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int EnumAdapters(IntPtr factory, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate int GetDesc(IntPtr adapter, out AdapterDescription description);
    internal static T Method<T>(IntPtr instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));
    [StructLayout(LayoutKind.Sequential)] internal struct MemoryStatus
    {
        internal uint Length, Load;
        internal ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    // x64 API layouts. Other counters/identifiers are deliberately not exposed or retained.
    [StructLayout(LayoutKind.Explicit, Size = 104)] internal struct PerformanceInfo
    {
        [FieldOffset(0)] internal uint Size;
        [FieldOffset(8)] internal nuint CommitTotal;
        [FieldOffset(16)] internal nuint CommitLimit;
        [FieldOffset(80)] internal nuint PageSize;
    }
    [StructLayout(LayoutKind.Explicit, Size = 312, CharSet = CharSet.Unicode)] internal struct AdapterDescription
    {
        [FieldOffset(0), MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        [FieldOffset(256)] internal uint Vendor;
        [FieldOffset(272)] internal nuint DedicatedVideo;
        [FieldOffset(280)] internal nuint DedicatedSystem;
        [FieldOffset(288)] internal nuint SharedSystem;
        [FieldOffset(304)] internal uint Flags;
    }
}
