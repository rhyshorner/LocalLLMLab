using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Connectivity;

internal readonly record struct TcpOwnershipRow(uint State, IPAddress Address, int Port, IPAddress RemoteAddress, int RemotePort, uint ProcessId);

internal static class WindowsTcpOwnership
{
    [StructLayout(LayoutKind.Sequential)] private struct V4
    { internal uint State, Address, Port, RemoteAddress, RemotePort, ProcessId; }
    [StructLayout(LayoutKind.Sequential)] private struct V6
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] internal byte[] Address;
        internal uint Scope, Port;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] internal byte[] RemoteAddress;
        internal uint RemoteScope, RemotePort, State, ProcessId;
    }
    [DllImport("iphlpapi.dll")] private static extern uint GetExtendedTcpTable(nint table, ref uint size, bool order, uint family, int tableClass, uint reserved);
    private static int Port(uint raw) => unchecked((ushort)IPAddress.NetworkToHostOrder((short)(raw & 0xffff)));

    internal static IReadOnlyList<TcpOwnershipRow> Snapshot()
    {
        var rows = new List<TcpOwnershipRow>();
        foreach (uint family in new uint[] { 2, 23 })
        {
            uint size = 0;
            uint error = GetExtendedTcpTable(0, ref size, false, family, 5, 0);
            if (error != 122 && error != 0) throw new EndpointSecurityException("tcp-table");
            bool read = false;
            for (int attempt = 0; attempt < 3 && !read; attempt++)
            {
                if (size < 4 || size > 64 * 1024 * 1024) throw new EndpointSecurityException("tcp-table-size");
                uint capacity = size;
                nint buffer = Marshal.AllocHGlobal(checked((int)capacity));
                try
                {
                    error = GetExtendedTcpTable(buffer, ref size, false, family, 5, 0);
                    if (error == 122) continue;
                    if (error != 0) throw new EndpointSecurityException("tcp-table");
                    int count = Marshal.ReadInt32(buffer);
                    int stride = family == 2 ? Marshal.SizeOf<V4>() : Marshal.SizeOf<V6>();
                    if (count < 0 || 4L + (long)count * stride > capacity) throw new EndpointSecurityException("tcp-table-layout");
                    for (int i = 0; i < count; i++)
                    {
                        nint item = buffer + 4 + i * stride;
                        if (family == 2)
                        {
                            var row = Marshal.PtrToStructure<V4>(item);
                            rows.Add(new(row.State, new IPAddress(BitConverter.GetBytes(row.Address)), Port(row.Port),
                                new IPAddress(BitConverter.GetBytes(row.RemoteAddress)), Port(row.RemotePort), row.ProcessId));
                        }
                        else
                        {
                            var row = Marshal.PtrToStructure<V6>(item);
                            rows.Add(new(row.State, new IPAddress(row.Address, row.Scope), Port(row.Port),
                                new IPAddress(row.RemoteAddress, row.RemoteScope), Port(row.RemotePort), row.ProcessId));
                        }
                    }
                    read = true;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            if (!read) throw new EndpointSecurityException("tcp-table-changed");
        }
        return rows;
    }

    internal static int SelectPort(int requested)
    {
        if (requested is < 0 or > 65535) throw new EndpointSecurityException("invalid-port");
        try
        {
            if (requested != 0 && Snapshot().Any(r => r.State == 2 && r.Port == requested))
                throw new EndpointSecurityException("port-occupied");
            using var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true };
            reservation.Bind(new IPEndPoint(IPAddress.Loopback, requested));
            return ((IPEndPoint)reservation.LocalEndPoint!).Port; // Released hint, never an atomic reservation.
        }
        catch (SocketException) { throw new EndpointSecurityException("port-unavailable"); }
    }

    internal static bool VerifyListener(WindowsOwnedProcess process, int port)
    {
        if (!process.IsRunning) throw new EndpointSecurityException("owned-process-exited");
        var rows = Snapshot();
        var listening = rows.Where(r => r.State == 2).ToArray();
        if (listening.Any(r => r.Port == port && r.ProcessId != process.Id)) throw new EndpointSecurityException("unrelated-listener");
        var owned = listening.Where(r => r.ProcessId == process.Id).ToArray();
        if (owned.Any(r => !r.Address.Equals(IPAddress.Loopback) || r.Port != port)) throw new EndpointSecurityException("unexpected-owned-listener");
        if (!process.IsRunning) throw new EndpointSecurityException("owned-process-exited");
        return owned.Length == 1;
    }

    internal static void VerifyConnection(WindowsOwnedProcess process, int port, int clientPort)
    {
        if (!VerifyListener(process, port)) throw new EndpointSecurityException("owned-listener-missing");
        bool matches = Snapshot().Any(r => r.State == 5 && r.ProcessId == process.Id && r.Port == port &&
            r.Address.Equals(IPAddress.Loopback) && r.RemotePort == clientPort && r.RemoteAddress.Equals(IPAddress.Loopback));
        if (!matches || !process.IsRunning) throw new EndpointSecurityException("connected-owner-mismatch");
    }
}
