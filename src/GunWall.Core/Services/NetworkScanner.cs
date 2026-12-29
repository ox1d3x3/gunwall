using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace GunWall.Services;

/// <summary>
/// Discovers devices on the local network(s). It pings every host across each
/// active private IPv4 /24 the machine is attached to (handling multiple
/// adapters — Wi-Fi, Ethernet, VPN, virtual switches), then reads the system
/// ARP table to map IP to MAC. Names come from reverse DNS, NetBIOS and mDNS
/// (<see cref="MdnsResolver"/>, which also supplies the friendly name and model a
/// device announces). Pure managed / IP Helper — no driver, no external
/// services. Best-effort throughout.
/// </summary>
public sealed class NetworkScanner
{
    public sealed record Device(string Ip, string Mac, string Host, string Os = "",
                               string Kind = "", string Vendor = "", string Note = "",
                               string Name = "", string Model = "", string Services = "",
                               bool Blocked = false, bool Unscanned = false, bool New = false)
    {
        /// <summary>Listed because it is blocked, not because the scan found it (0.99.279).</summary>
        public static Device Of(BlockedDeviceRow b) => new(b.Addresses.FirstOrDefault(a => !a.Contains(':')) ?? "", b.Mac, "",
            Kind: b.Here ? "" : "not seen now", Name: b.Name, Blocked: true, Unscanned: true);

        /// <summary>The same row of the list. An address alone may be somebody else's by now.</summary>
        public bool SameRow(Device other) => Unscanned || other.Unscanned ? Mac == other.Mac : Ip == other.Ip;

        /// <summary>The list's own order: blocked ones on top.</summary>
        public (bool, uint) RowOrder => (!Blocked, IpOrder);

        /// <summary>FLAGS as text, for sorting and copying.</summary>
        public string Flags => ((Blocked ? "Blocked " : New ? "New " : "") + Kind).TrimEnd();

        /// <summary>Tooltip for the NAME column: where the name came from, the
        /// model and what the device announced. Null when there is nothing to
        /// add, so no empty tooltip box appears.</summary>
        public string? NameTip
        {
            get
            {
                var lines = new List<string>();
                if (Name.Length > 0 && !Blocked) lines.Add("Announced by the device on your network (mDNS / Bonjour).");
                if (Model.Length > 0) lines.Add("Model: " + Model);
                if (Services.Length > 0) lines.Add("Announces: " + Services);
                return lines.Count == 0 ? null : string.Join("\n", lines);
            }
        }

        /// <summary>True when this device chose its own MAC, so a note attached to
        /// it will be lost the next time it randomises. Derived rather than stored
        /// separately, so it cannot disagree with the NOTE column beside it.</summary>
        public bool MacIsRandom => IsRandomisedMac(Mac);

        /// <summary>The address as a number, so a sorted list puts .2 before .10.</summary>
        public uint IpOrder => IPAddress.TryParse(Ip, out var a) && a.AddressFamily == AddressFamily.InterNetwork
            ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(a.GetAddressBytes()) : uint.MaxValue;
    }

    /// <summary>Supplies the note for a device. Set by the host, like Oui.</summary>
    public static Func<string, string>? NoteLookup { get; set; }

    /// <summary>Supplies vendor names, when a registry has been downloaded. Set by
    /// the host so the scanner does not own the table or its lifetime.</summary>
    public static OuiService? Oui { get; set; }

    /// <summary>TTL seen in each host's ping reply, keyed by address.
    ///
    /// The initial TTL an operating system stamps on outgoing packets is one of
    /// the few things that leaks its identity without probing for it, and the
    /// reply was already being received and thrown away here.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _ttl = new();

    /// <summary>A guess at the operating system from the reply TTL.
    ///
    /// Every common stack starts at 64, 128 or 255, and each router on the way
    /// subtracts one - so rounding UP to the nearest of those recovers the
    /// original. On a LAN the hop count is normally zero or one, which is what
    /// makes this reliable enough to show at all.
    ///
    /// It is a GUESS and is labelled as one. TTL can be changed by policy, a
    /// hardened host may lie deliberately, and 64 covers Linux, macOS, Android
    /// and iOS alike - so the label names the family it can actually distinguish
    /// rather than inventing a precision it does not have. Anything unrecognised
    /// returns empty rather than a nearest match: a blank cell is honest, and a
    /// confident wrong answer about what is on someone's network is not.</summary>
    private static string GuessOs(int ttl)
    {
        if (ttl <= 0) return "";
        if (ttl <= 64  && ttl >= 52)  return "Linux / macOS / Android";
        if (ttl <= 128 && ttl >= 116) return "Windows";
        if (ttl <= 255 && ttl >= 243) return "Router / embedded";
        return "";
    }

    /// <summary>Everything a scan asks the network and Windows for, so that its order can be
    /// checked without a network.</summary>
    internal sealed record Net(Func<List<string>> Prefixes, Func<string, Task<int>> Ping, Func<IEnumerable<(string Ip, string Mac)>> Neighbours,
        Func<Task<Dictionary<string, MdnsResolver.Info>>> Announced, Func<string, Task<string>> HostName, Func<string, Task<string>> AskName);

    private static readonly Net Real = new(GetLocalSubnetPrefixes, PingAsync, ReadArpTable,
        () => MdnsResolver.DiscoverAsync(TimeSpan.FromMilliseconds(1200)), ResolveHostAsync,
        ip => MdnsResolver.ReverseNameAsync(ip, TimeSpan.FromMilliseconds(900)));

    /// <summary>Finds the devices. <paramref name="found"/> is called twice for each, on any
    /// thread: when it is there, and again once its name was looked up.</summary>
    public static Task<List<Device>> ScanAsync(Action<Device>? found = null) => Task.Run(() => ScanAsync(found, Real));

    internal static async Task<List<Device>> ScanAsync(Action<Device>? found, Net net)
    {
        // Gather every private /24 the machine sits on (across all adapters).
        var prefixes = net.Prefixes();
        if (prefixes.Count == 0) prefixes.Add("192.168.1."); // sensible fallback

        // Cleared per scan: a device that has since gone, or been replaced at
        // the same address, must not inherit the previous run's reading.
        _ttl.Clear();

        // mDNS discovery runs alongside the ping sweep rather than after it,
        // so it adds little or nothing to the scan time (0.99.181).
        var mdnsTask = AnnouncedAsync(net);
        var pings = Task.WhenAll(prefixes.SelectMany(prefix => Enumerable.Range(1, 254).Select(i => Task.Run(async () =>
        {
            string ip = prefix + i;
            try { if (await net.Ping(ip) is > 0 and var ttl) _ttl[ip] = ttl; } catch { }
        }))));

        // The ARP table is read while the pings are out, and each device's name asked for as
        // soon as it is in there (0.99.278). Every valid private unicast neighbour across ALL
        // adapters - do NOT restrict to a single guessed subnet (that was the bug that hid LAN
        // devices behind a VPN adapter).
        var gateways = GetGateways();
        var macs = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        var names = new Dictionary<string, Task<(string Host, MdnsResolver.Info? M, bool Announced)>>();
        for (bool last = false; !last;)
        {
            last = pings.IsCompleted;   // asked before the table is read: one more look after the last ping
            foreach (var (ip, mac) in net.Neighbours())
            {
                if (!IsRealLanIp(ip)) continue;
                macs[ip] = mac;
                if (names.ContainsKey(ip)) continue;
                found?.Invoke(Describe(ip, mac, "", null, gateways));
                names[ip] = NameAsync(ip);
            }
            if (!last) await Task.WhenAny(pings, Task.Delay(150));
        }

        async Task<(string, MdnsResolver.Info?, bool)> NameAsync(string ip)
        {
            var asked = net.HostName(ip);   // beside mDNS, so neither adds to the other
            (await mdnsTask).TryGetValue(ip, out var m);
            // Asked directly only when discovery did not already give a host name.
            string mdnsHost = m is { Host.Length: > 0 } ? m.Host : await net.AskName(ip);
            // Reverse DNS / NetBIOS keep priority for the HOST column - they
            // are what the router or the machine itself registered. mDNS fills
            // the blanks, which on a home network is most rows.
            string host = await asked;
            bool announced = host.Length == 0 && mdnsHost.Length > 0;
            if (announced) host = mdnsHost;
            found?.Invoke(Describe(ip, macs[ip], host, m, gateways));
            return (host, m, announced);
        }

        await Task.WhenAll(names.Values);
        // Once more at the end: by now every ping reply is in, and the last MAC.
        var devices = names.Select(n => Describe(n.Key, macs[n.Key], n.Value.Result.Host, n.Value.Result.M, gateways)).ToList();
        devices.Sort((a, b) => CompareIp(a.Ip, b.Ip));

        // One line per scan, so a report of "no names" shows which source was
        // silent rather than leaving it to guesswork.
        var mdns = await mdnsTask;
        int hostMdns = names.Values.Count(n => n.Result.Announced);
        DiagnosticLog.Log($"Network scan: {devices.Count} device(s). Names announced over mDNS: {devices.Count(d => d.Name.Length > 0)}. "
            + $"Host names: reverse DNS or NetBIOS {devices.Count(d => d.Host.Length > 0) - hostMdns}, mDNS {hostMdns}. "
            + $"mDNS answered for {mdns.Count} address(es).");
        // One line per device that answered, naming the service its name came
        // from - so an odd name in a report can be traced to its source (0.99.187).
        foreach (var (mip, mi) in mdns.OrderBy(k => k.Key, StringComparer.Ordinal).Take(40))
            DiagnosticLog.Log($"  mDNS {mip}: name '{mi.Name}'"
                + (mi.NameFrom.Length > 0 ? $" from {mi.NameFrom}" : "")
                + $", host '{mi.Host}', announces [{mi.Services}].");
        return devices;
    }

    /// <summary>What was announced over mDNS; nothing when that fails, which must not cost the devices.</summary>
    private static async Task<Dictionary<string, MdnsResolver.Info>> AnnouncedAsync(Net net)
    {
        try { return await net.Announced(); }
        catch (Exception ex) { DiagnosticLog.LogException("Network scan: mDNS", ex); return new(); }
    }

    /// <summary>Notes come from the engine, which can be away; that must not cost the devices either.</summary>
    private static string Note(string mac)
    {
        try { return NoteLookup?.Invoke(mac) ?? ""; } catch { return ""; }
    }

    private static Device Describe(string ip, string mac, string host, MdnsResolver.Info? m, HashSet<string> gateways)
    {
        // A known gateway overrides the TTL guess. "Linux / macOS /
        // Android" for the router is correct and useless; "Router
        // (gateway)" comes from the routing table and is a fact.
        bool gateway = gateways.Contains(ip);
        return new Device(ip, mac, host,
            gateway ? "Router (gateway)" : _ttl.TryGetValue(ip, out int t) ? GuessOs(t) : "",
            gateway ? "Gateway" : IsRandomisedMac(mac) ? "Randomised MAC" : "",
            Oui?.Lookup(mac) ?? "", Note(mac), m?.Name ?? "", m?.Model ?? "", m?.Services ?? "");
    }

    /// <summary>The TTL left in the reply, 0 without one. Pinging forces an ARP exchange even if
    /// ICMP is dropped, so the device still lands in the ARP table.</summary>
    private static async Task<int> PingAsync(string ip)
    {
        using var p = new Ping();
        var reply = await p.SendPingAsync(ip, 600);
        return reply is { Status: IPStatus.Success, Options: not null } ? reply.Options.Ttl : 0;   // Options is null on some failure paths
    }

    /// <summary>Every default-gateway address this machine has.
    ///
    /// Read from the routing table, so it is KNOWN rather than guessed. The TTL
    /// heuristic labels a router "Linux / macOS / Android" and is technically
    /// right - most consumer routers do run Linux - while telling the reader
    /// nothing. "Router (gateway)" is a fact the machine already holds, and a fact
    /// beats an inference wherever one is available.</summary>
    private static HashSet<string> GetGateways()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var ni in NetworkMonitor.IpAdapters())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var g in ni.GetIPProperties().GatewayAddresses)
                {
                    var a = g?.Address;
                    if (a == null) continue;
                    string t = a.ToString();
                    // A gateway of 0.0.0.0 means "none configured" on some adapters.
                    if (t.Length > 0 && t != "0.0.0.0" && t != "::") set.Add(t);
                }
            }
        }
        catch { }
        return set;
    }

    /// <summary>True when a MAC is locally administered - i.e. randomised.
    ///
    /// Bit 1 of the first octet is the U/L flag: set means the address was chosen
    /// by the device rather than assigned by a manufacturer. Every modern phone
    /// randomises its MAC per network by default, which is why a vendor lookup
    /// returns nothing for them. Saying "randomised" is far more useful than
    /// leaving the cell blank, because blank reads as a failure to look up rather
    /// than as a deliberate privacy feature working correctly.
    ///
    /// Computed from the address itself, so no lookup table and nothing to go
    /// stale.</summary>
    internal static bool IsRandomisedMac(string mac)
    {
        if (string.IsNullOrEmpty(mac) || mac.Length < 2) return false;
        return int.TryParse(mac[..2], System.Globalization.NumberStyles.HexNumber,
                            null, out int first) && (first & 0x02) != 0;
    }

    /// <summary>All private /24 prefixes the machine is attached to.</summary>
    private static List<string> GetLocalSubnetPrefixes()
    {
        var prefixes = new List<string>();
        try
        {
            foreach (var ni in NetworkMonitor.IpAdapters())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (!IsPrivate(ip)) continue;
                    string prefix = ip[..(ip.LastIndexOf('.') + 1)];
                    if (!prefixes.Contains(prefix)) prefixes.Add(prefix);
                }
            }
        }
        catch { }
        return prefixes;
    }

    private static bool IsPrivate(string ip)
    {
        var p = ip.Split('.');
        if (p.Length != 4 || !int.TryParse(p[0], out int a) || !int.TryParse(p[1], out int b))
            return false;
        if (a == 10) return true;                          // 10.0.0.0/8
        if (a == 192 && b == 168) return true;             // 192.168.0.0/16
        if (a == 172 && b >= 16 && b <= 31) return true;   // 172.16.0.0/12
        if (a == 169 && b == 254) return true;             // link-local
        return false;
    }

    /// <summary>A real LAN neighbour IP (private, not network/broadcast/multicast).</summary>
    private static bool IsRealLanIp(string ip)
    {
        if (!IsPrivate(ip)) return false;
        var p = ip.Split('.');
        if (!int.TryParse(p[3], out int last)) return false;
        if (last == 0 || last == 255) return false;        // network / broadcast
        if (int.TryParse(p[0], out int a) && a >= 224) return false; // multicast
        return true;
    }

    private static async Task<string> ResolveHostAsync(string ip)
    {
        try
        {
            // Short timeout so a device without a PTR record doesn't stall.
            var task = Dns.GetHostEntryAsync(ip);
            _ = task.ContinueWith(t => { _ = t.Exception; },
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
            if (await Task.WhenAny(task, Task.Delay(1200)) == task &&
                task.Status == TaskStatus.RanToCompletion)
                return task.Result.HostName;
        }
        catch { }

        // Reverse DNS answers for almost nothing on a home network - one device in
        // nine, in the reported scan - because a PTR record only exists if the
        // router bothered to publish one. NetBIOS is the fallback that actually
        // works there: Windows machines, NAS boxes and printers all answer a node
        // status query on their own, without any server having recorded them.
        return await NetBiosNameAsync(ip);
    }

    /// <summary>Asks a host its own NetBIOS name (UDP 137, node status query).
    ///
    /// The wire format is small and fixed, so it is built by hand rather than
    /// marshalled: a 12-byte header, then the wildcard name "*" padded to 16 bytes
    /// and first-level encoded, then QTYPE=NBSTAT(0x21) QCLASS=IN(0x01).
    ///
    /// The reply carries a name table; the first entry is the machine name, padded
    /// with spaces to 15 characters with a one-byte suffix. Group names and the
    /// __MSBROWSE__ entry are skipped, since the workgroup is not what anyone
    /// looking at this column wants.
    ///
    /// Every length is bounds-checked against the actual datagram before it is
    /// read. A reply is unauthenticated data from an unknown device on the local
    /// network, so it is treated as hostile input rather than as a well-formed
    /// packet that happens to have arrived.</summary>
    private static async Task<string> NetBiosNameAsync(string ip)
    {
        try
        {
            if (!IPAddress.TryParse(ip, out var addr)) return "";

            var query = new byte[50];
            query[0] = 0x82; query[1] = 0x28;   // transaction id, arbitrary
            query[2] = 0x00; query[3] = 0x00;   // flags: standard query
            query[5] = 0x01;                    // one question
            query[12] = 0x20;                   // encoded name length: 32 bytes
            // "*" then 15 NULs, first-level encoded as two nibbles per byte.
            query[13] = (byte)('C' + 0);        // 'C','K' encodes '*' (0x2A)
            query[14] = (byte)('K');
            for (int i = 15; i < 45; i++) query[i] = (byte)'A';   // 'A','A' encodes 0x00
            query[45] = 0x00;                   // end of name
            query[46] = 0x00; query[47] = 0x21; // QTYPE = NBSTAT
            query[48] = 0x00; query[49] = 0x01; // QCLASS = IN

            using var udp = new System.Net.Sockets.UdpClient();
            udp.Client.ReceiveTimeout = 900;
            await udp.SendAsync(query, query.Length, new IPEndPoint(addr, 137));

            var recv = udp.ReceiveAsync();
            if (await Task.WhenAny(recv, Task.Delay(900)) != recv) return "";
            byte[] r = recv.Result.Buffer;

            // header(12) + echoed question(34) + RR name/type/class/ttl(12) +
            // rdlength(2) = 60, then a one-byte name count.
            const int NamesCountOffset = 56;
            if (r.Length <= NamesCountOffset) return "";
            int count = r[NamesCountOffset];
            int p = NamesCountOffset + 1;

            for (int i = 0; i < count && p + 18 <= r.Length; i++, p += 18)
            {
                string name = System.Text.Encoding.ASCII.GetString(r, p, 15).Trim();
                byte suffix = r[p + 15];
                bool group = (r[p + 16] & 0x80) != 0;
                if (group || suffix != 0x00) continue;          // workgroup entry
                if (name.Length == 0 || name.StartsWith("\u0001", StringComparison.Ordinal)) continue;
                return name;
            }
        }
        catch { }
        return "";
    }

    private static int CompareIp(string a, string b)
    {
        try
        {
            var pa = a.Split('.'); var pb = b.Split('.');
            for (int i = 0; i < 4; i++)
            {
                int c = int.Parse(pa[i]).CompareTo(int.Parse(pb[i]));
                if (c != 0) return c;
            }
        }
        catch { }
        return string.CompareOrdinal(a, b);
    }

    // ---- ARP table via IP Helper (GetIpNetTable) ----
    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int GetIpNetTable(IntPtr pIpNetTable, ref int pdwSize, bool bOrder);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_IPNETROW
    {
        public int dwIndex;
        public int dwPhysAddrLen;
        public byte mac0; public byte mac1; public byte mac2;
        public byte mac3; public byte mac4; public byte mac5;
        public byte mac6; public byte mac7;
        public int dwAddr;
        public int dwType;
    }

    private static IEnumerable<(string Ip, string Mac)> ReadArpTable()
    {
        var results = new List<(string, string)>();
        int size = 0;
        GetIpNetTable(IntPtr.Zero, ref size, false);  // first call sizes the buffer
        if (size <= 0) return results;

        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (GetIpNetTable(buffer, ref size, false) != 0) return results;
            int count = Marshal.ReadInt32(buffer);
            int rowSize = Marshal.SizeOf<MIB_IPNETROW>();
            IntPtr ptr = buffer + 4;
            for (int i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<MIB_IPNETROW>(ptr);
                ptr += rowSize;
                if (row.dwPhysAddrLen != 6) continue;        // Ethernet MACs only
                if (row.dwType == 2) continue;               // skip INVALID entries
                var ipBytes = BitConverter.GetBytes(row.dwAddr);
                string ip = $"{ipBytes[0]}.{ipBytes[1]}.{ipBytes[2]}.{ipBytes[3]}";
                string mac = $"{row.mac0:X2}:{row.mac1:X2}:{row.mac2:X2}:" +
                             $"{row.mac3:X2}:{row.mac4:X2}:{row.mac5:X2}";
                if (mac == "00:00:00:00:00:00" || mac == "FF:FF:FF:FF:FF:FF") continue;
                results.Add((ip, mac));
            }
        }
        catch { }
        finally { Marshal.FreeHGlobal(buffer); }
        return results;
    }
}
