using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>
/// Reads live network state straight from Windows:
///  - Active TCP connections with owning process IDs (IP Helper API).
///  - Cumulative bytes sent/received per adapter (managed APIs) so the UI can
///    derive a real-time throughput graph from successive deltas.
///
/// Everything here is read-only observation of the local machine. No data
/// leaves the device.
/// </summary>
public sealed class NetworkMonitor
{
    // ---- IP Helper API ------------------------------------------------------
    private const int AF_INET = 2;
    private const int AF_INET6 = 23;
    private const int TCP_TABLE_OWNER_PID_ALL = 5;
    private const uint ERROR_INSUFFICIENT_BUFFER = 122;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref int pdwSize, bool bOrder,
        int ulAf, int tableClass, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public uint localPort;   // low 16 bits, network byte order
        public uint remoteAddr;
        public uint remotePort;  // low 16 bits, network byte order
        public uint owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCP6ROW_OWNER_PID
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] localAddr;
        public uint localScopeId;
        public uint localPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] remoteAddr;
        public uint remoteScopeId;
        public uint remotePort;
        public uint state;
        public uint owningPid;
    }

    /// <summary>Enumerates current TCP connections (IPv4 + IPv6) with owning PIDs.</summary>
    public List<ConnectionInfo> GetTcpConnections()
    {
        var result = new List<ConnectionInfo>();
        // Each read is isolated: if one address family or table fails (e.g. an
        // IPv6 quirk on some adapters), the others still populate. Previously a
        // single failing read threw and left the whole connection list empty.
        try { ReadTcpTable(AF_INET, result); } catch { }
        try { ReadTcpTable(AF_INET6, result); } catch { }
        try { ReadUdpTable(AF_INET, result); } catch { }
        try { ReadUdpTable(AF_INET6, result); } catch { }
        return result;
    }

    // ---- UDP listeners ------------------------------------------------------
    private const int UDP_TABLE_OWNER_PID = 1;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(
        IntPtr pUdpTable, ref int pdwSize, bool bOrder,
        int ulAf, int tableClass, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_UDPROW_OWNER_PID
    {
        public uint localAddr;
        public uint localPort;
        public uint owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_UDP6ROW_OWNER_PID
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] localAddr;
        public uint localScopeId;
        public uint localPort;
        public uint owningPid;
    }

    private void ReadUdpTable(int family, List<ConnectionInfo> output)
    {
        int size = 0;
        GetExtendedUdpTable(IntPtr.Zero, ref size, true, family, UDP_TABLE_OWNER_PID, 0);

        IntPtr table = IntPtr.Zero;
        try
        {
            uint err = ERROR_INSUFFICIENT_BUFFER;
            for (int attempt = 0; attempt < 6 && err == ERROR_INSUFFICIENT_BUFFER; attempt++)
            {
                if (size <= 0) return;
                if (table != IntPtr.Zero) Marshal.FreeHGlobal(table);
                table = Marshal.AllocHGlobal(size);
                err = GetExtendedUdpTable(table, ref size, true, family, UDP_TABLE_OWNER_PID, 0);
            }
            if (err != 0) return;

            int numEntries = Marshal.ReadInt32(table);
            IntPtr rowPtr = IntPtr.Add(table, 4);

            if (family == AF_INET)
            {
                int rowSize = Marshal.SizeOf<MIB_UDPROW_OWNER_PID>();
                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);
                    output.Add(new ConnectionInfo
                    {
                        ProcessId = (int)row.owningPid,
                        Protocol = "UDP",
                        LocalAddress = new IPAddress(row.localAddr).ToString(),
                        LocalPort = NetworkToHostPort(row.localPort),
                        RemoteAddress = "",
                        RemotePort = 0,
                        State = "Listen"
                    });
                }
            }
            else
            {
                int rowSize = Marshal.SizeOf<MIB_UDP6ROW_OWNER_PID>();
                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<MIB_UDP6ROW_OWNER_PID>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);
                    output.Add(new ConnectionInfo
                    {
                        ProcessId = (int)row.owningPid,
                        Protocol = "UDP",
                        LocalAddress = new IPAddress(row.localAddr).ToString(),
                        LocalPort = NetworkToHostPort(row.localPort),
                        RemoteAddress = "",
                        RemotePort = 0,
                        State = "Listen"
                    });
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(table);
        }
    }

    private void ReadTcpTable(int family, List<ConnectionInfo> output)
    {
        int size = 0;
        // First call sizes the buffer (returns ERROR_INSUFFICIENT_BUFFER).
        GetExtendedTcpTable(IntPtr.Zero, ref size, true, family, TCP_TABLE_OWNER_PID_ALL, 0);

        IntPtr table = IntPtr.Zero;
        try
        {
            // Retry: on a busy machine the table can grow between the sizing call
            // and the data read, returning ERROR_INSUFFICIENT_BUFFER. Re-size and
            // retry so the list never comes back empty under load.
            uint err = ERROR_INSUFFICIENT_BUFFER;
            for (int attempt = 0; attempt < 6 && err == ERROR_INSUFFICIENT_BUFFER; attempt++)
            {
                if (size <= 0) return;
                if (table != IntPtr.Zero) Marshal.FreeHGlobal(table);
                table = Marshal.AllocHGlobal(size);
                err = GetExtendedTcpTable(table, ref size, true, family, TCP_TABLE_OWNER_PID_ALL, 0);
            }
            if (err != 0) return;

            int numEntries = Marshal.ReadInt32(table);
            IntPtr rowPtr = IntPtr.Add(table, 4);

            if (family == AF_INET)
            {
                int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);

                    output.Add(new ConnectionInfo
                    {
                        ProcessId = (int)row.owningPid,
                        Protocol = "TCP",
                        LocalAddress = new IPAddress(row.localAddr).ToString(),
                        LocalPort = NetworkToHostPort(row.localPort),
                        RemoteAddress = new IPAddress(row.remoteAddr).ToString(),
                        RemotePort = NetworkToHostPort(row.remotePort),
                        State = DescribeState(row.state)
                    });
                }
            }
            else
            {
                int rowSize = Marshal.SizeOf<MIB_TCP6ROW_OWNER_PID>();
                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<MIB_TCP6ROW_OWNER_PID>(rowPtr);
                    rowPtr = IntPtr.Add(rowPtr, rowSize);

                    output.Add(new ConnectionInfo
                    {
                        ProcessId = (int)row.owningPid,
                        Protocol = "TCP",
                        LocalAddress = new IPAddress(row.localAddr).ToString(),
                        LocalPort = NetworkToHostPort(row.localPort),
                        RemoteAddress = new IPAddress(row.remoteAddr).ToString(),
                        RemotePort = NetworkToHostPort(row.remotePort),
                        State = DescribeState(row.state)
                    });
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(table);
        }
    }

    private static int NetworkToHostPort(uint port)
    {
        // Port sits in the low 16 bits in network byte order.
        return (int)(IPAddress.NetworkToHostOrder((short)(port & 0xFFFF)) & 0xFFFF);
    }

    private static string DescribeState(uint state) => state switch
    {
        1 => "Closed",
        2 => "Listen",
        3 => "SYN-Sent",
        4 => "SYN-Received",
        5 => "Established",
        6 => "FIN-Wait-1",
        7 => "FIN-Wait-2",
        8 => "Close-Wait",
        9 => "Closing",
        10 => "Last-ACK",
        11 => "Time-Wait",
        12 => "Delete-TCB",
        _ => "Unknown"
    };

    // ---- Bandwidth ----------------------------------------------------------

    /// <summary>
    /// The adapters that carry IP. Ask here, never Windows directly: on .NET 10 its
    /// list also holds every filter layer bound to a card, each with the card's own type,
    /// state and byte counters. Four adapters became 22, and Ethernet traffic was counted
    /// five times (0.99.265).
    /// </summary>
    public static IEnumerable<NetworkInterface> IpAdapters() =>
        NetworkInterface.GetAllNetworkInterfaces().Where(CarriesIp);

    internal static bool CarriesIp(NetworkInterface ni) =>
        ni.Supports(NetworkInterfaceComponent.IPv4) || ni.Supports(NetworkInterfaceComponent.IPv6);

    /// <summary>A VPN's or an overlay network's adapter. 53 is IF_TYPE_PROP_VIRTUAL
    /// (ipifcons.h), what WireGuard, Wintun and Tailscale report.</summary>
    internal static bool IsTunnel(NetworkInterface ni)
    {
        if (ni.NetworkInterfaceType is NetworkInterfaceType.Tunnel or (NetworkInterfaceType)53) return true;
        string d = (ni.Description + " " + ni.Name).ToLowerInvariant();
        return d.Contains("vpn") || d.Contains("wintun") || d.Contains("wireguard")
            || d.Contains("tap-") || d.Contains("zerotier") || d.Contains("tailscale");
    }

    /// <summary>The adapters whose bytes add up to this PC's traffic. What goes through a
    /// tunnel also goes through the card below it, so a tunnel counts only on its own.</summary>
    internal static NetworkInterface[] Counted(IEnumerable<NetworkInterface> adapters)
    {
        var up = adapters.Where(n => CarriesIp(n) && n.OperationalStatus == OperationalStatus.Up
                                     && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
        var cards = up.Where(n => !IsTunnel(n) && n.NetworkInterfaceType != NetworkInterfaceType.Ppp).ToArray();
        return cards.Length > 0 ? cards : up;
    }

    private const long ListEveryMs = 30_000;
    private volatile NetworkInterface[]? _adapters;
    private volatile bool _changed;
    private long _listedMs;
    private readonly Dictionary<string, (long Rx, long Tx)> _seen = new();   // under itself, with the totals
    private long _rx, _tx;

    public NetworkMonitor() => NetworkChange.NetworkAddressChanged += (_, _) => _changed = true;

    /// <summary>
    /// Bytes received and sent since the first call; the caller subtracts two of them. Asking
    /// Windows for the adapters takes 6 to 10 ms, reading them half of one, so they are listed
    /// again when an address changed, and every 30 seconds (0.99.265; every second before,
    /// which was most of what the window did while hidden).
    /// </summary>
    public (long received, long sent) GetCumulativeBytes()
    {
        long now = Environment.TickCount64;
        if (_adapters == null || _changed || now - _listedMs >= ListEveryMs)
        {
            _changed = false;   // before the listing: a change during it lists again
            bool first = _adapters == null;
            var counted = Counted(NetworkInterface.GetAllNetworkInterfaces());
            Use(counted);
            _listedMs = now;
            if (first) DiagnosticLog.Log("Throughput: counted on " + (counted.Length == 0 ? "no adapter"
                : string.Join(", ", counted.Select(n => $"{n.Name} [{n.NetworkInterfaceType}]"))) + ".");
        }
        return ReadKnownAdapters();
    }

    /// <summary>One that is left out starts anew when it counts again: a tunnel is counted only
    /// while no card is up, and must not bring what it moved in between.</summary>
    internal void Use(NetworkInterface[] adapters)
    {
        lock (_seen)
        {
            foreach (string id in _seen.Keys.Except(adapters.Select(n => n.Id)).ToList()) _seen.Remove(id);
            _adapters = adapters;
        }
    }

    /// <summary>The same from the adapters already listed (0.99.246): for the graph, which
    /// reads four times a second on the window's thread.</summary>
    public (long received, long sent) ReadKnownAdapters()
    {
        lock (_seen)
        {
            foreach (var nic in _adapters ?? Array.Empty<NetworkInterface>())
            {
                // Each on its own: some tunnel drivers throw here, and one of them must not
                // stop the count of the others.
                try { var s = nic.GetIPStatistics(); Count(nic.Id, s.BytesReceived, s.BytesSent); }
                catch { }
            }
            return (_rx, _tx);
        }
    }

    /// <summary>Adds what an adapter moved since it was last read. One seen for the first time
    /// adds nothing, and neither does one that was reset: a cable plugged in again would
    /// otherwise add everything since Windows started to one second.</summary>
    internal (long Rx, long Tx) Count(string id, long rx, long tx)
    {
        if (_seen.TryGetValue(id, out var was))
        {
            _rx += Math.Max(0, rx - was.Rx);
            _tx += Math.Max(0, tx - was.Tx);
        }
        _seen[id] = (rx, tx);
        return (_rx, _tx);
    }
}
