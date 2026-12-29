using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace GunWall.Services;

/// <summary>A device on the network this PC does not talk to (0.99.279). Part of the profile.</summary>
public sealed class BlockedDevice
{
    /// <summary>Hardware address, as <see cref="FirewallManager.MacKey"/> writes it.</summary>
    public string Mac { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime SinceUtc { get; set; }
}

/// <summary>An address a blocked device has or had, and its filters. Belongs to this PC and is
/// never exported.</summary>
public sealed record DeviceAddress
{
    public string Mac { get; init; } = "";
    public string Address { get; init; } = "";
    public string Adapter { get; init; } = "";
    /// <summary>Hardware address of the router it was seen behind, "" on a network without one,
    /// null while that is not known. Behind another router the address is somebody else's.</summary>
    public string? Router { get; init; }
    public List<ulong> FilterIds { get; set; } = new();
}

/// <summary>For the window. Note says why the block is not in force, or "".</summary>
public sealed record BlockedDeviceRow(string Mac, string Name, DateTime SinceUtc, List<string> Addresses, bool Here, string Note);

/// <summary>Who has an address. Sure: confirmed within the last seconds, not remembered.</summary>
public sealed record Neighbour(string Address, string Mac, ulong Adapter, bool Sure);

/// <param name="Gateways">IPv4 first.</param>
/// <param name="Dns">DNS servers on this very network; one on the internet is nobody's neighbour.</param>
public sealed record LanAdapter(string Id, ulong Luid, bool Up, string Own, List<string> Gateways, List<string> Dns)
{
    /// <summary>Who gave this PC its address. Blocked, the address would run out and the network with it.</summary>
    public List<string> Dhcp { get; init; } = new();
    public IEnumerable<string> Needed => Gateways.Concat(Dns).Concat(Dhcp).Distinct();
}

/// <summary>The networks as Windows sees them now. Neighbours is null when they could not be read.</summary>
public sealed record LanView(List<LanAdapter> Adapters, List<Neighbour>? Neighbours);

/// <summary>
/// Keeps blocked devices blocked (0.99.279). A rule can only name an address, and addresses change
/// hands: this follows the device by its hardware address, lets an address go when somebody else
/// has it, and never holds the router, the DNS or the DHCP server of this PC. Facts in, filters out through
/// the two functions it is given; it asks Windows nothing itself.
///
/// What is not known changes nothing. Not thread-safe: call from the engine thread.
/// </summary>
public sealed class DeviceKeeper
{
    public const int MaxDevices = 64, MaxName = 64;
    private const int MaxAddresses = 16, MaxQuestions = 16;
    private const long AskEveryMs = 30_000, RetryMs = 60_000, HereMs = 90_000;

    private readonly Func<string, ulong, List<ulong>> _add;
    private readonly Func<List<ulong>, List<ulong>> _remove;
    private readonly Dictionary<string, long> _seen = new(), _asked = new(), _refused = new();
    private readonly Dictionary<string, string> _paused = new();   // hardware address, and what it is to this PC
    private HashSet<(string, string)>? _onThisNetwork;

    private static string Key(DeviceAddress x) => x.Address + x.Adapter;

    /// <param name="add">Blocks one address on one adapter, both ways, or throws.</param>
    /// <param name="remove">Returns the filters Windows still holds.</param>
    public DeviceKeeper(Func<string, ulong, List<ulong>> add, Func<List<ulong>, List<ulong>> remove) => (_add, _remove) = (add, remove);

    /// <summary>A single device's address: not none, not everybody's, not a group's.</summary>
    public static bool ValidMac(string key) =>
        key.Length == 12 && key.All(Uri.IsHexDigit) && key != "000000000000" && (Convert.ToByte(key[..2], 16) & 1) == 0;

    /// <summary>A device chooses its own name.</summary>
    public static string CleanName(string name)
    {
        name = ShownName.Safe(name).Trim();
        return name.Length == 0 ? "Device without a name" : name.Length > MaxName ? name[..MaxName] : name;
    }

    public static string ShownMac(string key) => string.Join(":", key.Chunk(2).Select(c => new string(c)));

    /// <summary>The router's hardware address, "" on a network without one, null while it is not known.</summary>
    private static string? RouterOf(LanAdapter a, List<Neighbour> who) =>
        a.Gateways.Count == 0 ? "" : who.Find(n => n.Adapter == a.Luid && n.Address == a.Gateways[0])?.Mac;

    /// <summary>What this PC cannot do without, and what for, by hardware address.</summary>
    private static Dictionary<string, string> Needed(LanView view, List<Neighbour> who)
    {
        var needed = new Dictionary<string, string>();
        foreach (var a in view.Adapters.Where(a => a.Up))
            foreach (var n in who.Where(n => n.Adapter == a.Luid))
                if (a.Gateways.Contains(n.Address)) needed[n.Mac] = "router";
                else if (a.Dns.Contains(n.Address)) needed.TryAdd(n.Mac, "DNS server");
                else if (a.Dhcp.Contains(n.Address)) needed.TryAdd(n.Mac, "DHCP server");
        return needed;
    }

    /// <summary>Why this device cannot be blocked, or "".</summary>
    public static string WhyNot(LanView view, string mac)
    {
        if (!ValidMac(mac)) return "This device has no hardware address GunWall can follow.";
        if (view.Adapters.Any(a => a.Own == mac)) return "This is this PC.";
        var who = view.Neighbours ?? new();
        var on = view.Adapters.Where(a => a.Up && who.Any(n => n.Adapter == a.Luid && n.Mac == mac)).ToList();
        if (on.Count == 0) return "The device does not answer now. Scan the network again, then block it.";
        if (Needed(view, who).TryGetValue(mac, out var role))
            return role == "router" ? "This is your router. Blocking it would cut off the internet."
                 : role == "DNS server" ? "This PC uses this device as its DNS server. Blocking it would cut off the internet."
                                        : "This device gives this PC its network address. Blocking it would cut off the internet.";
        return on.Any(a => RouterOf(a, who) == null) ? "GunWall cannot tell yet which device is your router. Try again in a moment." : "";
    }

    /// <summary>Brings the filters in line with what is on the network. True when the profile changed.</summary>
    public bool Apply(StoreData data, LanView view, long nowMs, List<UpkeepNotice> notices)
    {
        var who = view.Neighbours ?? new();
        var blocked = data.BlockedDevices.Select(d => d.Mac).ToHashSet();
        var up = view.Adapters.Where(a => a.Up && a.Luid != 0).ToDictionary(a => a.Luid);
        var list = data.DeviceAddresses.ToList();
        bool changed = false;

        foreach (var n in who)
        {
            if (!up.TryGetValue(n.Adapter, out var a)) continue;
            string? router = RouterOf(a, who);
            int i = list.FindIndex(x => x.Address == n.Address && x.Adapter == a.Id);
            if (blocked.Contains(n.Mac))
            {
                if (n.Sure) _seen[n.Mac] = nowMs;
                var now = new DeviceAddress { Mac = n.Mac, Address = n.Address, Adapter = a.Id, Router = router ?? (i >= 0 ? list[i].Router : null) };
                if (i < 0) list.Add(now);
                else if (list[i].Mac != now.Mac || list[i].Router != now.Router) list[i] = now with { FilterIds = list[i].FilterIds };
                else continue;
                changed = true;
            }
            // Only an answer proves a new owner: a remembered one may be from before.
            else if (n.Sure && i >= 0 && (list[i].Router == null || router == null || list[i].Router == router))
            {
                if (list[i].Mac.Length > 0) { list[i] = list[i] with { Mac = "" }; changed = true; }
            }
        }
        foreach (string mac in blocked)
            for (var its = list.Where(x => x.Mac == mac).ToList(); its.Count > MaxAddresses; its.RemoveAt(0))
            {
                var oldest = its.Find(x => !who.Any(n => n.Address == x.Address && n.Mac == mac)) ?? its[0];
                its.Remove(oldest); its.Insert(0, oldest);
                list[list.IndexOf(oldest)] = oldest with { Mac = "" };
                changed = true;
            }

        // While the router or one of the servers does not show, one that was let through stays so.
        var needed = Needed(view, who);
        bool allKnown = view.Neighbours != null && up.Values.All(a => a.Needed.All(g => who.Any(n => n.Adapter == a.Luid && n.Address == g)));
        foreach (string mac in _paused.Keys.Where(m => !blocked.Contains(m) || allKnown && !needed.ContainsKey(m)).ToList()) _paused.Remove(mac);
        foreach (var d in data.BlockedDevices)
            if (needed.TryGetValue(d.Mac, out var role) && !(_paused.TryGetValue(d.Mac, out var was) && was == role))
            {
                _paused[d.Mac] = role;
                notices.Add(UpkeepNotice.ForPausedDevice(d.Name, role));
            }

        LanAdapter? AdapterOf(DeviceAddress x) => view.Adapters.Find(a => a.Id == x.Adapter && a.Luid != 0);
        bool Here(DeviceAddress x) => AdapterOf(x) is { } a && (!a.Up || x.Router == null || RouterOf(a, who) is not { } r || r == x.Router);
        bool Wanted(DeviceAddress x) => blocked.Contains(x.Mac) && Here(x) && !_paused.ContainsKey(x.Mac)
            && AdapterOf(x) is { } a && !a.Needed.Contains(x.Address);
        _onThisNetwork = list.Where(x => blocked.Contains(x.Mac) && Here(x)).Select(x => (x.Address, x.Adapter)).ToHashSet();

        // New ones first, then the old ones go.
        var missing = list.Where(x => data.StrictMode && x.FilterIds.Count == 0 && Wanted(x)).ToList();
        foreach (string gone in _refused.Keys.Except(missing.Select(Key)).ToList()) _refused.Remove(gone);
        bool logged = false;
        foreach (var x in missing)
        {
            if (_refused.TryGetValue(Key(x), out long tried) && nowMs - tried < RetryMs) continue;
            try { x.FilterIds = _add(x.Address, AdapterOf(x)!.Luid); changed |= x.FilterIds.Count > 0; _refused.Remove(Key(x)); }
            catch (Exception ex)
            {
                _refused[Key(x)] = nowMs;   // this one waits; the others are not held up
                if (!logged) DiagnosticLog.LogException("Blocked devices: a filter was refused", ex);
                logged = true;
            }
        }
        foreach (var x in list.Where(x => x.FilterIds.Count > 0 && !(data.StrictMode && Wanted(x))))
        {
            x.FilterIds = _remove(x.FilterIds);
            changed = true;
        }
        changed |= list.RemoveAll(x => !blocked.Contains(x.Mac) && x.FilterIds.Count == 0) > 0;
        if (changed) data.DeviceAddresses = list;   // a new list: the old one may be being read
        return changed;
    }

    /// <summary>The addresses to ask the network about now. Windows confirms who has an address only
    /// when this PC sends something there, which is what the block prevents.</summary>
    public List<(string Address, ulong Luid)> Questions(StoreData data, LanView? last, long nowMs)
    {
        var due = new List<(string Address, ulong Luid, string Key)>();
        foreach (var x in data.DeviceAddresses.Where(x => _onThisNetwork?.Contains((x.Address, x.Adapter)) == true))
            if (last?.Adapters.Find(a => a.Id == x.Adapter && a.Up) is { } on
                && (!_asked.TryGetValue(Key(x), out long t) || nowMs - t >= AskEveryMs))
                due.Add((x.Address, on.Luid, Key(x)));
        due = due.OrderBy(q => _asked.GetValueOrDefault(q.Key, long.MinValue)).Take(MaxQuestions).ToList();
        if (_asked.Count > 4 * MaxDevices * MaxAddresses) _asked.Clear();
        foreach (var q in due) _asked[q.Key] = nowMs;
        return due.Select(q => (q.Address, q.Luid)).ToList();
    }

    public List<BlockedDeviceRow> Rows(StoreData data, long nowMs) => data.BlockedDevices.Select(d =>
    {
        var its = data.DeviceAddresses.Where(x => x.Mac == d.Mac && (_onThisNetwork == null || _onThisNetwork.Contains((x.Address, x.Adapter)))).ToList();
        string note = !data.StrictMode ? "Not in force: protection is off."
            : _paused.TryGetValue(d.Mac, out var role) ? $"Paused: it is this PC's {role} now."
            : its.Count(x => _refused.ContainsKey(Key(x))) is > 0 and var no ? $"Windows refused the rules for {no} of its {its.Count} address{(its.Count == 1 ? "" : "es")}. GunWall tries again every minute."
            : its.Any(x => x.FilterIds.Count > 0) ? ""
            : "Not on this network. It is blocked as soon as it shows up.";
        return new BlockedDeviceRow(ShownMac(d.Mac), d.Name, d.SinceUtc, its.Select(x => x.Address).Distinct().OrderBy(a => a.Contains(':')).ToList(),
                                    _seen.TryGetValue(d.Mac, out long t) && nowMs - t < HereMs, note);
    }).ToList();

    /// <summary>The blocked device this address belongs to, while its block is in force.</summary>
    public static string? NameAt(StoreData data, string address)
    {
        if (data.BlockedDevices.Count == 0 || string.IsNullOrEmpty(address)) return null;
        int scope = address.IndexOf('%');
        if (scope > 0) address = address[..scope];
        var at = data.DeviceAddresses.FirstOrDefault(x => x.Address == address && x.FilterIds.Count > 0);
        return at == null ? null : data.BlockedDevices.FirstOrDefault(d => d.Mac == at.Mac)?.Name;
    }
}

/// <summary>Reads the adapters and who is beside them from Windows.</summary>
internal static class LanProbe
{
    /// <param name="ask">Asked for on the network itself (ARP, or a neighbour request for IPv6).</param>
    /// <param name="alsoDns">DNS servers used though no adapter names them: GunWall's resolver stands in between.</param>
    /// <param name="findNeeded">Also ask for a router or server Windows does not know yet.</param>
    public static LanView Look(List<(string Address, ulong Luid)> ask, IReadOnlyList<string> alsoDns, bool findNeeded, int waitMs)
    {
        var adapters = Adapters(alsoDns);
        var answers = Ask(ask, waitMs);
        var rows = Table();
        if (rows != null && findNeeded)
            answers.AddRange(Ask(adapters.Where(a => a.Up).SelectMany(a => a.Needed.Select(g => (Address: g, a.Luid)))
                .Where(q => !rows.Any(n => n.Adapter == q.Luid && n.Address == q.Address)).ToList(), waitMs));
        if (rows != null)
            foreach (var n in answers)
            {
                rows.RemoveAll(r => r.Address == n.Address && r.Adapter == n.Adapter);
                rows.Add(n);
            }
        return new(adapters, rows);
    }

    /// <summary>A device's addresses now, and why it cannot be blocked. For the panel, which asks
    /// as the signed-in user; the engine looks again itself.</summary>
    public static (List<string> Addresses, string WhyNot) About(string mac)
    {
        string key = FirewallManager.MacKey(mac);
        var view = Look(new(), Array.Empty<string>(), true, 1_500);
        return ((view.Neighbours ?? new()).Where(n => n.Mac == key).Select(n => n.Address).Distinct().ToList(), DeviceKeeper.WhyNot(view, key));
    }

    private static string Plain(IPAddress ip) => new IPAddress(ip.GetAddressBytes()).ToString();   // without the scope

    private static List<LanAdapter> Adapters(IReadOnlyList<string> alsoDns)
    {
        var list = new List<LanAdapter>();
        foreach (var ni in NetworkMonitor.IpAdapters())
        {
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel || !Guid.TryParse(ni.Id, out var guid)) continue;
            var (gateways, dns, dhcp) = (new List<string>(), new List<string>(), new List<string>());
            bool up = ni.OperationalStatus == OperationalStatus.Up;
            if (up)
                try
                {
                    var p = ni.GetIPProperties();
                    gateways = p.GatewayAddresses.Select(g => g.Address).Where(g => !g.Equals(IPAddress.Any) && !g.Equals(IPAddress.IPv6Any))
                                .OrderBy(g => g.AddressFamily == AddressFamily.InterNetworkV6).Select(Plain).Distinct().ToList();
                    List<string> Near(IEnumerable<IPAddress> servers) =>
                        servers.Where(s => p.UnicastAddresses.Any(u => SameNetwork(u.Address, u.PrefixLength, s))).Select(Plain).Distinct().ToList();
                    dns = Near(p.DnsAddresses.Concat(alsoDns.Select(s => IPAddress.TryParse(s, out var ip) ? ip : IPAddress.None)));
                    dhcp = Near(p.DhcpServerAddresses);
                }
                catch (NetworkInformationException) { }   // went away meanwhile
            list.Add(new(guid.ToString("B").ToUpperInvariant(), NetworkProbe.LuidOf(guid), up, Convert.ToHexString(ni.GetPhysicalAddress().GetAddressBytes()), gateways, dns) { Dhcp = dhcp });
        }
        return list;
    }

    internal static bool SameNetwork(IPAddress own, int prefix, IPAddress other)
    {
        if (own.AddressFamily != other.AddressFamily || own.Equals(other)) return false;
        var (a, b) = (own.GetAddressBytes(), other.GetAddressBytes());
        for (int bit = 0; bit < prefix; bit++)
            if (((a[bit / 8] ^ b[bit / 8]) & (0x80 >> (bit % 8))) != 0) return false;
        return true;
    }

    // MIB_IPNET_ROW2 and SOCKADDR_INET from netioapi.h and ws2ipdef.h (SDK 10.0.26100). In an address the
    // family comes first, IPv4 is at 4 and IPv6 at 8; NL_NEIGHBOR_STATE is from nldef.h.
    private const ushort AF_INET = 2, AF_INET6 = 23;
    private const int NlnsStale = 4, NlnsReachable = 5, NlnsPermanent = 6, NlnsProbe = 2, NlnsDelay = 3;
    private const uint ERROR_NOT_FOUND = 1168;

    [StructLayout(LayoutKind.Sequential)]
    internal struct MIB_IPNET_ROW2
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 28)] public byte[] Address;
        public uint InterfaceIndex;
        public ulong InterfaceLuid;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] PhysicalAddress;
        public uint PhysicalAddressLength;
        public int State;
        public byte Flags;
        public uint ReachabilityTime;
    }

    [DllImport("iphlpapi.dll")] private static extern uint GetIpNetTable2(ushort family, out IntPtr table);
    [DllImport("iphlpapi.dll")] private static extern void FreeMibTable(IntPtr table);
    [DllImport("iphlpapi.dll")] private static extern uint ResolveIpNetEntry2(ref MIB_IPNET_ROW2 row, IntPtr sourceAddress);

    private static Neighbour? Read(MIB_IPNET_ROW2 row, bool sure)
    {
        ushort family = BitConverter.ToUInt16(row.Address, 0);
        if (family is not (AF_INET or AF_INET6) || row.PhysicalAddressLength != 6) return null;
        string mac = Convert.ToHexString(row.PhysicalAddress, 0, 6);
        return DeviceKeeper.ValidMac(mac)
            ? new(new IPAddress(family == AF_INET ? row.Address.AsSpan(4, 4) : row.Address.AsSpan(8, 16)).ToString(), mac, row.InterfaceLuid, sure) : null;
    }

    /// <summary>Everybody Windows knows. Null when it does not say.</summary>
    private static List<Neighbour>? Table()
    {
        uint r = GetIpNetTable2(0, out IntPtr table);
        if (r == ERROR_NOT_FOUND) return new();
        if (r != 0) { DiagnosticLog.Log($"Blocked devices: the neighbour table could not be read (0x{r:X8})."); return null; }
        try
        {
            var list = new List<Neighbour>();
            int size = Marshal.SizeOf<MIB_IPNET_ROW2>();
            for (int i = 0, count = Marshal.ReadInt32(table); i < count; i++)   // the rows start at 8: they are aligned
            {
                var row = Marshal.PtrToStructure<MIB_IPNET_ROW2>(table + 8 + i * size);
                if (row.State is NlnsProbe or NlnsDelay or NlnsStale or NlnsReachable or NlnsPermanent
                    && Read(row, row.State is NlnsReachable or NlnsPermanent) is { } n) list.Add(n);
            }
            return list;
        }
        finally { FreeMibTable(table); }
    }

    private static List<Neighbour> Ask(List<(string Address, ulong Luid)> who, int waitMs)
    {
        var asked = who.Select(q => Task.Run(() =>
        {
            var ip = IPAddress.Parse(q.Address);
            var row = new MIB_IPNET_ROW2 { Address = new byte[28], PhysicalAddress = new byte[32], InterfaceLuid = q.Luid };
            bool four = ip.AddressFamily == AddressFamily.InterNetwork;
            BitConverter.TryWriteBytes(row.Address, four ? AF_INET : AF_INET6);
            ip.GetAddressBytes().CopyTo(row.Address, four ? 4 : 8);
            return ResolveIpNetEntry2(ref row, IntPtr.Zero) == 0 ? Read(row, true) : null;
        })).ToArray();
        try { Task.WaitAll(asked, waitMs); } catch (AggregateException ex) { DiagnosticLog.LogException("Blocked devices: asking the network", ex); }
        return asked.Where(t => t.IsCompletedSuccessfully && t.Result != null).Select(t => t.Result!).ToList();   // no answer says nothing
    }
}
