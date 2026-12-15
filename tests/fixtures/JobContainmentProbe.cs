// Disposable synthetic validation only. No inference runtime or model is used.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

public static class JobContainmentProbe
{
    const uint KillOnClose = 0x2000, ActiveLimit = 8, ProcessMemory = 0x100, JobMemory = 0x200;
    const uint Suspended = 4, NoWindow = 0x08000000, ExtendedStartup = 0x00080000;
    static string Exe { get { return Process.GetCurrentProcess().MainModule.FileName; } }
    static string Root;
    static readonly List<string> Results = new List<string>();
    static readonly List<Process> Witnesses = new List<Process>();
    static int Checks;

    [StructLayout(LayoutKind.Sequential)] struct BasicLimits {
        public long ProcessTime, JobTime;
        public uint Flags;
        public UIntPtr MinWorkingSet, MaxWorkingSet;
        public uint ActiveProcesses;
        public UIntPtr Affinity;
        public uint Priority, Scheduling;
    }
    [StructLayout(LayoutKind.Sequential)] struct IoCounters { public ulong A, B, C, D, E, F; }
    [StructLayout(LayoutKind.Sequential)] struct ExtendedLimits {
        public BasicLimits Basic;
        public IoCounters Io;
        public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }
    [StructLayout(LayoutKind.Sequential)] struct CpuLimits { public uint Flags, Rate; }
    [StructLayout(LayoutKind.Sequential)] struct Accounting {
        public long User, Kernel, PeriodUser, PeriodKernel;
        public uint PageFaults, TotalProcesses, ActiveProcesses, TerminatedProcesses;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct StartupInfo {
        public int Size;
        public string Reserved, Desktop, Title;
        public uint X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public ushort ShowWindow, ReservedBytes;
        public IntPtr ReservedPointer, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)] struct StartupInfoEx { public StartupInfo Startup; public IntPtr Attributes; }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo { public IntPtr Process, Thread; public uint ProcessId, ThreadId; }
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetHandleInformation(IntPtr handle, out uint flags);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int type, IntPtr info, uint length);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool QueryInformationJobObject(IntPtr job, int type, IntPtr info, uint length, IntPtr returned);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, uint flags, ref IntPtr size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string application, StringBuilder command, IntPtr processSecurity, IntPtr threadSecurity, bool inherit, uint flags, IntPtr environment, string directory, ref StartupInfoEx startup, out ProcessInfo info);

    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); Checks++; }
    static void Win(bool value, string message) { if (!value) throw new Win32Exception(Marshal.GetLastWin32Error(), message); }
    static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
    static void Write(string directory, string name, string value) { File.WriteAllText(Path.Combine(directory, name), value); }
    static bool WaitFile(string path, int milliseconds) {
        Stopwatch timer = Stopwatch.StartNew();
        while (!File.Exists(path) && timer.ElapsedMilliseconds < milliseconds) Thread.Sleep(10);
        return File.Exists(path);
    }
    static Process Start(string mode, string directory, string extra) {
        ProcessStartInfo start = new ProcessStartInfo(Exe, mode + " " + Quote(directory) + " " + extra);
        start.UseShellExecute = false; start.CreateNoWindow = true; start.WorkingDirectory = directory;
        Process process = Process.Start(start);
        IntPtr handle = process.Handle; // Pin this exact instance, never search by name or port.
        Witnesses.Add(process);
        return process;
    }
    static Process Observe(string marker) {
        string[] identity = File.ReadAllText(marker).Split('|');
        Process process = Process.GetProcessById(int.Parse(identity[0]));
        IntPtr handle = process.Handle;
        Require(process.StartTime.ToUniversalTime().Ticks == long.Parse(identity[1]), "PID creation identity changed");
        Witnesses.Add(process);
        return process;
    }
    static void Identity(string directory, string role, Process process) {
        Write(directory, role + ".identity", process.Id + "|" + process.StartTime.ToUniversalTime().Ticks);
    }
    static void StopExact(Process process) {
        if (!process.HasExited) process.Kill();
        Require(process.WaitForExit(5000), "Exact process did not exit");
    }
    static void SetStruct<T>(IntPtr job, int type, T value) {
        IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(T)));
        try { Marshal.StructureToPtr(value, memory, false); Win(SetInformationJobObject(job, type, memory, (uint)Marshal.SizeOf(typeof(T))), "Set job info"); }
        finally { Marshal.FreeHGlobal(memory); }
    }
    static T GetStruct<T>(IntPtr job, int type) {
        IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(T)));
        try { Win(QueryInformationJobObject(job, type, memory, (uint)Marshal.SizeOf(typeof(T)), IntPtr.Zero), "Query job info"); return (T)Marshal.PtrToStructure(memory, typeof(T)); }
        finally { Marshal.FreeHGlobal(memory); }
    }
    static IntPtr NewJob(bool resources) {
        IntPtr job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try {
            ExtendedLimits limits = new ExtendedLimits(); limits.Basic.Flags = KillOnClose;
            if (resources) {
                // Two synthetic workers; measure helper accounting independently of limit semantics.
                limits.Basic.Flags |= ActiveLimit | ProcessMemory | JobMemory; limits.Basic.ActiveProcesses = 2;
                limits.ProcessMemory = new UIntPtr(128UL * 1024 * 1024); limits.JobMemory = new UIntPtr(256UL * 1024 * 1024);
            }
            SetStruct(job, 9, limits);
            uint handleFlags; Win(GetHandleInformation(job, out handleFlags), "Get job handle flags");
            Require((handleFlags & 1) == 0, "Job handle must not be inherited");
            return job;
        } catch { CloseHandle(job); throw; }
    }
    // Atomic job assignment at creation; suspend until ownership is independently checked.
    static ProcessInfo CreateOwned(IntPtr job, string mode, string directory, uint extraFlags) {
        IntPtr size = IntPtr.Zero, attributes = IntPtr.Zero, handles = IntPtr.Zero;
        bool initialized = false;
        ProcessInfo info;
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
        try {
            attributes = Marshal.AllocHGlobal(size);
            Win(InitializeProcThreadAttributeList(attributes, 1, 0, ref size), "Initialize attributes"); initialized = true;
            handles = Marshal.AllocHGlobal(IntPtr.Size); Marshal.WriteIntPtr(handles, job);
            Win(UpdateProcThreadAttribute(attributes, 0, new IntPtr(0x0002000D), handles, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero), "Job-list attribute");
            StartupInfoEx startup = new StartupInfoEx(); startup.Startup.Size = Marshal.SizeOf(typeof(StartupInfoEx)); startup.Attributes = attributes;
            Win(CreateProcessW(Exe, new StringBuilder(Quote(Exe) + " " + mode + " " + Quote(directory)), IntPtr.Zero, IntPtr.Zero, false, Suspended | NoWindow | ExtendedStartup | extraFlags, IntPtr.Zero, directory, ref startup, out info), "Atomic contained CreateProcess");
            return info;
        } finally {
            if (initialized) DeleteProcThreadAttributeList(attributes);
            if (attributes != IntPtr.Zero) Marshal.FreeHGlobal(attributes);
            if (handles != IntPtr.Zero) Marshal.FreeHGlobal(handles);
        }
    }

    static int Worker(string mode, string directory) {
        Identity(directory, mode, Process.GetCurrentProcess());
        Process leaf = null;
        try {
            if (mode == "root") {
                leaf = Start("leaf", directory, "");
                if (File.Exists(Path.Combine(directory, "resource-mode"))) {
                    try { using (Process extra = Process.Start(new ProcessStartInfo(Exe, "extra " + Quote(directory)) { UseShellExecute = false, CreateNoWindow = true })) {
                        // Windows may return a handle to a child already terminated by the job limit.
                        bool exited = extra != null && extra.WaitForExit(1000);
                        bool executed = File.Exists(Path.Combine(directory, "extra.identity"));
                        if (exited && !executed) Write(directory, "process-limit", "rejected-terminated|" + extra.ExitCode);
                        else {
                            if (extra != null && !extra.HasExited) { extra.Kill(); extra.WaitForExit(3000); }
                            Write(directory, "process-limit", "unexpected-success");
                        }
                    } } catch (Win32Exception error) { Write(directory, "process-limit", "rejected|" + error.NativeErrorCode); }
                }
                Write(directory, "root-ready", "ready");
            }
            Stopwatch bound = Stopwatch.StartNew();
            while (!File.Exists(Path.Combine(directory, mode + ".stop")) && bound.ElapsedMilliseconds < 15000) Thread.Sleep(10);
            if (leaf != null) { Write(directory, "leaf.stop", "stop"); if (!leaf.WaitForExit(3000)) leaf.Kill(); leaf.WaitForExit(3000); }
            Write(directory, mode + ".normal", "normal");
            return 0;
        } finally { if (leaf != null) { if (!leaf.HasExited) leaf.Kill(); leaf.Dispose(); } }
    }

    static int Owner(string directory, string scenario) {
        IntPtr job = IntPtr.Zero; ProcessInfo info = new ProcessInfo();
        Process child = null, leaf = null;
        try {
            bool resources = scenario == "resources";
            job = NewJob(resources);
            if (resources) {
                SetStruct(job, 15, new CpuLimits { Flags = 5, Rate = 2000 });
                ExtendedLimits limits = GetStruct<ExtendedLimits>(job, 9);
                CpuLimits cpu = GetStruct<CpuLimits>(job, 15);
                Require(limits.Basic.ActiveProcesses == 2 && limits.ProcessMemory.ToUInt64() == 128UL * 1024 * 1024 && limits.JobMemory.ToUInt64() == 256UL * 1024 * 1024, "Resource readback mismatch");
                Require(cpu.Flags == 5 && cpu.Rate == 2000, "CPU cap readback mismatch");
                Write(directory, "resource-readback", "processes=2;processCommitMiB=128;jobCommitMiB=256;cpuRate=2000;flags=5");
                Write(directory, "resource-mode", "test-only");
            }
            if (scenario == "invalid") {
                bool failed = false;
                try { info = CreateOwned(IntPtr.Zero, "root", directory, 0); }
                catch (Win32Exception error) { Write(directory, "invalid-result", error.NativeErrorCode.ToString()); failed = true; }
                Require(failed, "Invalid job assignment unexpectedly succeeded");
                Require(!File.Exists(Path.Combine(directory, "root.identity")), "Uncontained child executed after failed assignment");
                return 0;
            }
            info = CreateOwned(job, "root", directory, 0);
            child = Process.GetProcessById((int)info.ProcessId); IntPtr childHandle = child.Handle;
            bool member; Win(IsProcessInJob(info.Process, job, out member), "Check root membership"); Require(member, "Root not atomically assigned");
            Identity(directory, "owned-root", child);
            if (scenario == "suspended-crash") {
                Write(directory, "owner-ready", "suspended-member");
                Thread.Sleep(12000); return 9; // Controller kills this exact owner before resume.
            }
            Require(ResumeThread(info.Thread) != uint.MaxValue, "Resume failed"); CloseHandle(info.Thread); info.Thread = IntPtr.Zero;
            Require(WaitFile(Path.Combine(directory, "leaf.identity"), 5000), "Descendant did not start");
            leaf = Observe(Path.Combine(directory, "leaf.identity"));
            Win(IsProcessInJob(leaf.Handle, job, out member), "Check descendant membership"); Require(member, "Descendant escaped job");
            Accounting accounting = GetStruct<Accounting>(job, 1);
            Write(directory, "accounting", "active=" + accounting.ActiveProcesses + ";total=" + accounting.TotalProcesses + ";terminated=" + accounting.TerminatedProcesses);
            IntPtr members = Marshal.AllocHGlobal(264);
            try {
                Win(QueryInformationJobObject(job, 3, members, 264, IntPtr.Zero), "Query owned job members");
                List<string> memberIds = new List<string>();
                for (int index = 0; index < Marshal.ReadInt32(members, 4); index++) {
                    using (Process memberProcess = Process.GetProcessById((int)Marshal.ReadIntPtr(members, 8 + index * IntPtr.Size))) {
                        IntPtr memberHandle = memberProcess.Handle;
                        memberIds.Add(memberProcess.Id + "|" + memberProcess.StartTime.ToUniversalTime().Ticks + "|" + memberProcess.ProcessName);
                    }
                }
                File.WriteAllLines(Path.Combine(directory, "job-members"), memberIds.ToArray());
            } finally { Marshal.FreeHGlobal(members); }
            Require(accounting.ActiveProcesses >= 2 && accounting.ActiveProcesses <= 4, "Unexpected synthetic job member count: " + accounting.ActiveProcesses);
            Write(directory, "memberships", "root=true;leaf=true;active=" + accounting.ActiveProcesses + ";handleInheritable=false");
            Write(directory, "owner-ready", "contained-tree");
            if (scenario == "crash") { Thread.Sleep(12000); return 9; }
            Require(WaitFile(Path.Combine(directory, "owner.go"), 5000), "Controller go deadline");
            if (scenario == "normal" || resources) {
                Write(directory, "root.stop", "stop");
                Require(child.WaitForExit(5000) && leaf.WaitForExit(5000), "Normal tree shutdown timeout");
                Require(child.ExitCode == 0 && leaf.ExitCode == 0, "Normal workers did not exit zero");
            } else if (scenario == "force") {
                Win(TerminateJobObject(job, 73), "Terminate owned job");
                Require(child.WaitForExit(5000) && leaf.WaitForExit(5000), "Forced tree shutdown timeout");
                Require(child.ExitCode == 73 && leaf.ExitCode == 73, "Job termination exit codes differ");
            } else if (scenario == "close") {
                Win(CloseHandle(job), "Close last job handle"); job = IntPtr.Zero;
                Require(child.WaitForExit(5000) && leaf.WaitForExit(5000), "Last-close tree cleanup timeout");
            }
            Write(directory, "owner-success", "checks=" + Checks);
            return 0;
        } finally {
            if (job != IntPtr.Zero) CloseHandle(job);
            if (info.Thread != IntPtr.Zero) CloseHandle(info.Thread);
            if (info.Process != IntPtr.Zero) { if (child == null) TerminateProcess(info.Process, 91); CloseHandle(info.Process); }
            if (child != null) { if (!child.WaitForExit(5000)) child.Kill(); child.Dispose(); }
            if (leaf != null) { if (!leaf.WaitForExit(5000)) leaf.Kill(); leaf.Dispose(); }
        }
    }

    static int Controller(string directory, string selected) {
        Root = directory;
        Require(IntPtr.Size == 8, "Use 64-bit execution");
        Require(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), "Ordinary-user validation required");
        bool outer; Win(IsProcessInJob(Process.GetCurrentProcess().Handle, IntPtr.Zero, out outer), "Query enclosing job");
        Results.Add("Environment|64bit=true|administrator=false|controllerInOuterJob=" + outer);
        string sentinelDirectory = Path.Combine(directory, "unrelated"); Directory.CreateDirectory(sentinelDirectory);
        Process unrelated = Start("sentinel", sentinelDirectory, "");
        try {
            Require(WaitFile(Path.Combine(sentinelDirectory, "sentinel.identity"), 5000), "Unrelated sentinel start");
            long sentinelCreated = unrelated.StartTime.ToUniversalTime().Ticks;
            foreach (string scenario in selected.Split(',')) {
                Require(Array.IndexOf(new [] { "normal", "force", "close", "crash", "suspended-crash", "resources", "invalid" }, scenario) >= 0, "Unknown synthetic scenario");
                string run = Path.Combine(directory, scenario); Directory.CreateDirectory(run);
                Process owner = Start("owner", run, scenario);
                if (scenario == "invalid") {
                    Require(owner.WaitForExit(5000) && owner.ExitCode == 0, "Invalid-assignment test failed");
                    Require(File.Exists(Path.Combine(run, "invalid-result")) && !File.Exists(Path.Combine(run, "root.identity")), "Invalid assignment did not fail closed");
                    Results.Add(scenario + "|PASS|Win32=" + File.ReadAllText(Path.Combine(run, "invalid-result")));
                } else {
                    Require(WaitFile(Path.Combine(run, "owner-ready"), 7000), "Owner readiness failed: " + scenario);
                    Process child = Observe(Path.Combine(run, "owned-root.identity"));
                    Process leaf = scenario == "suspended-crash" ? null : Observe(Path.Combine(run, "leaf.identity"));
                    List<Process> allMembers = new List<Process>();
                    if (leaf != null) foreach (string identity in File.ReadAllLines(Path.Combine(run, "job-members"))) {
                        string[] fields = identity.Split('|');
                        Process member = Process.GetProcessById(int.Parse(fields[0])); IntPtr memberHandle = member.Handle;
                        Require(member.StartTime.ToUniversalTime().Ticks == long.Parse(fields[1]), "Job member identity changed");
                        Witnesses.Add(member); allMembers.Add(member);
                    }
                    if (scenario == "crash" || scenario == "suspended-crash") StopExact(owner);
                    else { Write(run, "owner.go", "go"); Require(owner.WaitForExit(7000) && owner.ExitCode == 0, "Owner scenario failed: " + scenario); }
                    Require(child.WaitForExit(5000), "Owned root remains: " + scenario);
                    if (leaf != null) Require(leaf.WaitForExit(5000), "Owned descendant remains: " + scenario);
                    foreach (Process member in allMembers) Require(member.WaitForExit(5000), "Owned job member remains: " + scenario);
                    if (scenario == "suspended-crash") Require(!File.Exists(Path.Combine(run, "root.identity")), "Suspended child executed before crash");
                    if (scenario == "resources") Require(File.ReadAllText(Path.Combine(run, "process-limit")).StartsWith("rejected"), "Third process was not refused");
                    Results.Add(scenario + "|PASS|owner=" + owner.Id + "|root=" + child.Id + "|leaf=" + (leaf == null ? "none" : leaf.Id.ToString()) + "|rootExit=" + child.ExitCode + (scenario == "resources" ? "|" + File.ReadAllText(Path.Combine(run, "resource-readback")) + "|third=" + File.ReadAllText(Path.Combine(run, "process-limit")) : ""));
                }
                Require(!unrelated.HasExited && unrelated.StartTime.ToUniversalTime().Ticks == sentinelCreated, "Unrelated sentinel was affected");
            }
            Write(sentinelDirectory, "sentinel.stop", "stop");
            Require(unrelated.WaitForExit(5000) && unrelated.ExitCode == 0, "Unrelated sentinel normal cleanup");
            Results.Add("unrelated-preserved|PASS|pid=" + unrelated.Id);
            Results.Add("controller-checks|" + Checks);
            return 0;
        } finally {
            bool clean = true;
            foreach (Process process in Witnesses) {
                try { if (!process.HasExited) { process.Kill(); if (!process.WaitForExit(5000)) clean = false; } }
                catch { clean = false; }
                finally { process.Dispose(); }
            }
            Results.Add("cleanup|allWitnessesExited=" + clean);
            File.WriteAllLines(Path.Combine(directory, "results.txt"), Results.ToArray());
            if (!clean) throw new InvalidOperationException("Validation cleanup incomplete");
        }
    }
    public static int Main(string[] args) {
        try {
            if (args[0] == "owner") return Owner(args[1], args[2]);
            if (args[0] == "controller") return Controller(args[1], args.Length > 2 ? args[2] : "normal,force,close,crash,suspended-crash,resources,invalid");
            return Worker(args[0], args[1]);
        } catch (Exception error) {
            if (args.Length > 1) File.WriteAllText(Path.Combine(args[1], "error-" + Process.GetCurrentProcess().Id + ".txt"), error.ToString());
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
