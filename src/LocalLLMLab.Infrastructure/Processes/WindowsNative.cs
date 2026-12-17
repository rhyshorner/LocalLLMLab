using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using LocalLLMLab.Application.Processes;

namespace LocalLLMLab.Infrastructure.Processes;

internal sealed class KernelHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public KernelHandle() : base(true) { }
    internal KernelHandle(nint value) : base(true) => SetHandle(value);
    internal int CloseError { get; private set; }
    protected override bool ReleaseHandle()
    {
        bool closed = WindowsNative.CloseHandle(handle);
        if (!closed) CloseError = Marshal.GetLastWin32Error();
        return closed;
    }
}

internal static class WindowsNative
{
    internal const uint KillOnClose = 0x2000;
    [StructLayout(LayoutKind.Sequential)] internal struct BasicLimits
    {
        internal long ProcessTime, JobTime;
        internal uint Flags;
        internal nuint MinWorkingSet, MaxWorkingSet;
        internal uint ActiveProcesses;
        internal nuint Affinity;
        internal uint Priority, Scheduling;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct IoCounters { internal ulong A, B, C, D, E, F; }
    [StructLayout(LayoutKind.Sequential)] internal struct ExtendedLimits
    {
        internal BasicLimits Basic;
        internal IoCounters Io;
        internal nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct CpuLimits { internal uint Flags, Rate; }
    [StructLayout(LayoutKind.Sequential)] internal struct Accounting
    {
        internal long User, Kernel, PeriodUser, PeriodKernel;
        internal uint Faults, Total, Active, Terminated;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct StartupInfo
    {
        internal int Size;
        internal nint Reserved, Desktop, Title;
        internal uint X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        internal ushort ShowWindow, ReservedBytes;
        internal nint ReservedPointer, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)] private struct StartupInfoEx { internal StartupInfo Startup; internal nint Attributes; }
    [StructLayout(LayoutKind.Sequential)] private struct ProcessInfo { internal nint Process, Thread; internal uint ProcessId, ThreadId; }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern KernelHandle CreateJobObjectW(nint security, string? name);
    [DllImport("kernel32.dll", SetLastError = true)] internal static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetHandleInformation(KernelHandle handle, out uint flags);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(KernelHandle job, int type, nint info, uint length);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool QueryInformationJobObject(KernelHandle job, int type, nint info, uint length, nint returned);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool IsProcessInJob(KernelHandle process, KernelHandle job, out bool result);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateJobObject(KernelHandle job, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(KernelHandle thread);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(nint process, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(nint process, out uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool InitializeProcThreadAttributeList(nint list, int count, uint flags, ref nint size);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool UpdateProcThreadAttribute(nint list, uint flags, nint attribute, nint value, nint size, nint previous, nint returned);
    [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(nint list);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(string application, StringBuilder command, nint processSecurity,
        nint threadSecurity, bool inherit, uint flags, nint environment, string directory,
        ref StartupInfoEx startup, out ProcessInfo info);

    private static void Check(bool success, string stage)
    {
        if (!success) throw new ProcessLifecycleException(stage, Marshal.GetLastWin32Error());
    }

    internal static KernelHandle CreateJob(ProcessResourceLimits resources)
    {
        KernelHandle job = CreateJobObjectW(0, null);
        try
        {
            Check(!job.IsInvalid, "create-job");
            var limits = new ExtendedLimits { Basic = new BasicLimits { Flags = KillOnClose } };
            if (resources.ActiveProcessLimit is uint count) { limits.Basic.Flags |= 8; limits.Basic.ActiveProcesses = count; }
            if (resources.ProcessCommitBytes is ulong process) { limits.Basic.Flags |= 0x100; limits.ProcessMemory = checked((nuint)process); }
            if (resources.JobCommitBytes is ulong total) { limits.Basic.Flags |= 0x200; limits.JobMemory = checked((nuint)total); }
            Set(job, 9, limits);
            var actual = Query<ExtendedLimits>(job, 9);
            if (actual.Basic.Flags != limits.Basic.Flags || actual.Basic.ActiveProcesses != limits.Basic.ActiveProcesses ||
                actual.ProcessMemory != limits.ProcessMemory || actual.JobMemory != limits.JobMemory)
                throw new ProcessLifecycleException("verify-job-limits");
            if (resources.CpuRateHundredthsPercent is uint rate)
            {
                Set(job, 15, new CpuLimits { Flags = 5, Rate = rate });
                var cpu = Query<CpuLimits>(job, 15);
                if (cpu.Flags != 5 || cpu.Rate != rate) throw new ProcessLifecycleException("verify-cpu-limit");
            }
            Check(GetHandleInformation(job, out uint flags), "job-inheritance");
            if ((flags & 1) != 0) throw new ProcessLifecycleException("job-inheritance");
            return job;
        }
        catch { job.Dispose(); throw; }
    }

    internal static (KernelHandle Process, KernelHandle Thread, int Id) CreateSuspended(
        KernelHandle job, string executable, string command, string environment, string directory, bool invalidAssignment)
    {
        nint size = 0, attributes = 0, jobList = 0, environmentPointer = 0;
        bool initialized = false, referenced = false;
        try
        {
            InitializeProcThreadAttributeList(0, 1, 0, ref size);
            if (size == 0) throw new ProcessLifecycleException("attribute-size", Marshal.GetLastWin32Error());
            attributes = Marshal.AllocHGlobal(size);
            Check(InitializeProcThreadAttributeList(attributes, 1, 0, ref size), "initialize-attributes");
            initialized = true;
            job.DangerousAddRef(ref referenced);
            jobList = Marshal.AllocHGlobal(nint.Size);
            Marshal.WriteIntPtr(jobList, invalidAssignment ? 0 : job.DangerousGetHandle());
            Check(UpdateProcThreadAttribute(attributes, 0, 0x2000D, jobList, nint.Size, 0, 0), "assign-job-attribute");
            environmentPointer = Marshal.StringToHGlobalUni(environment);
            var startup = new StartupInfoEx { Startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfoEx>() }, Attributes = attributes };
            const uint creationFlags = 4 | 0x08000000 | 0x00080000 | 0x400; // suspended, no window, extended, Unicode env
            Check(CreateProcessW(executable, new StringBuilder(command), 0, 0, false, creationFlags,
                environmentPointer, directory, ref startup, out ProcessInfo info), "create-contained-process");
            return (new KernelHandle(info.Process), new KernelHandle(info.Thread), checked((int)info.ProcessId));
        }
        finally
        {
            if (initialized) DeleteProcThreadAttributeList(attributes);
            if (attributes != 0) Marshal.FreeHGlobal(attributes);
            if (jobList != 0) Marshal.FreeHGlobal(jobList);
            if (environmentPointer != 0)
            {
                // Clear the explicit environment copy before releasing its native allocation.
                for (int i = 0; i <= environment.Length; i++) Marshal.WriteInt16(environmentPointer, i * 2, 0);
                Marshal.FreeHGlobal(environmentPointer);
            }
            if (referenced) job.DangerousRelease();
        }
    }

    internal static void VerifyMembership(KernelHandle process, KernelHandle job)
    {
        Check(IsProcessInJob(process, job, out bool member), "query-membership");
        if (!member) throw new ProcessLifecycleException("verify-membership");
    }
    internal static void Resume(KernelHandle thread) => Check(ResumeThread(thread) != uint.MaxValue, "resume-thread");
    internal static void Terminate(KernelHandle job) => Check(TerminateJobObject(job, 1), "terminate-job");
    internal static uint Active(KernelHandle job) => Query<Accounting>(job, 1).Active;

    internal static bool IsRunning(KernelHandle process)
    {
        bool referenced = false;
        try
        {
            process.DangerousAddRef(ref referenced);
            uint state = WaitForSingleObject(process.DangerousGetHandle(), 0);
            if (state == 258) return true;
            if (state == 0) return false;
            throw new ProcessLifecycleException("observe-identity", Marshal.GetLastWin32Error());
        }
        catch (ObjectDisposedException) { return false; }
        finally { if (referenced) process.DangerousRelease(); }
    }

    // The wait owns an additional native reference until exit. Disposing the public component
    // cannot close a process handle underneath an outstanding exit observer.
    internal static async Task<int> ObserveExitAsync(KernelHandle process)
    {
        bool referenced = false;
        try
        {
            process.DangerousAddRef(ref referenced);
            nint handle = process.DangerousGetHandle();
            while (true)
            {
                uint state = WaitForSingleObject(handle, 0);
                if (state == 0) { Check(GetExitCodeProcess(handle, out uint code), "exit-code"); return unchecked((int)code); }
                if (state != 258) throw new ProcessLifecycleException("observe-exit", Marshal.GetLastWin32Error());
                await Task.Delay(20).ConfigureAwait(false);
            }
        }
        finally { if (referenced) process.DangerousRelease(); }
    }

    private static void Set<T>(KernelHandle job, int type, T value) where T : struct
    {
        nint memory = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        try { Marshal.StructureToPtr(value, memory, false); Check(SetInformationJobObject(job, type, memory, (uint)Marshal.SizeOf<T>()), "configure-job"); }
        finally { Marshal.FreeHGlobal(memory); }
    }
    private static T Query<T>(KernelHandle job, int type) where T : struct
    {
        nint memory = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        try { Check(QueryInformationJobObject(job, type, memory, (uint)Marshal.SizeOf<T>(), 0), "query-job"); return Marshal.PtrToStructure<T>(memory); }
        finally { Marshal.FreeHGlobal(memory); }
    }
}
