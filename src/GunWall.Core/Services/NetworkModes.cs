using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace GunWall.Services;

public enum AdapterKind { Physical, Virtual, Unknown }

/// <summary>One network adapter as Windows reports it now. "" is "not known".</summary>
/// <param name="Router">Hardware address of the default gateway.</param>
/// <param name="WindowsId">The id Windows gave the network, with its <paramref name="Name"/>.</param>
/// <param name="HasNeighbours">It has a hardware address of its own, as Ethernet and Wi-Fi do. A
/// point-to-point tunnel has none: nobody is beside it.</param>
public sealed record NetworkAdapter(string Id, ulong Luid, AdapterKind Kind, bool Up, string Address = "", string Gateway = "",
                                    string Router = "", string WindowsId = "", string Name = "", bool HasNeighbours = true);

/// <summary>One line of the card. Id is "" while GunWall has not recognised the network.</summary>
public sealed record NetworkRow(string Id, string Name, bool Connected, bool Home, bool Router);
/// <param name="Closed">The rules for public networks are in place.</param>
public sealed record NetworkView(List<NetworkRow> Rows, bool Closed, string Note);

/// <summary>
/// Home and public networks (0.99.262): which adapters are closed to the other devices on
/// their network. Facts in, verdict out; it reads nothing from Windows and installs nothing.
///
/// Closed is the answer to everything that is not known: a network that is new, has no router
/// address yet, or went away. Left alone is only a virtual adapter without a router beside it
/// (VPN, WSL, virtual machines), so a home is not closed because of its VPN.
///
/// Not thread-safe: call from the engine thread.
/// </summary>
public sealed class NetworkModes
{
    /// <summary>A network is only called new once Windows has settled on its id: while it is
    /// "Identifying..." it has another one.</summary>
    public const long SettleMs = 10_000;
    /// <summary>After this long without an id from Windows, the router alone decides.</summary>
    public const long NoIdMs = 30_000;
    private const int MaxKnown = 50, MaxName = 64;

    private sealed record Seen(string WindowsId, string Address, string Router, long SinceMs);
    private readonly Dictionary<string, Seen> _seen = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<ulong> Closed { get; private set; } = new();
    public List<NetworkRow> Connected { get; private set; } = new();

    /// <summary>False only for a virtual adapter without a router beside it: a VPN, WSL.</summary>
    internal static bool MayHaveNeighbours(NetworkAdapter a) =>
        a.Kind != AdapterKind.Virtual || a is { Up: true, Gateway.Length: > 0, HasNeighbours: true };

    /// <summary>After sleep: the PC may be somewhere else.</summary>
    public void Forget() { _seen.Clear(); Connected = new(); }

    /// <summary>Judges every adapter. Returns the networks met for the first time, which are
    /// added to <paramref name="known"/> as public.</summary>
    public List<KnownNetwork> Judge(IReadOnlyList<NetworkAdapter> adapters, List<KnownNetwork> known, long nowMs, DateTime utc, out bool changed)
    {
        changed = false;
        var fresh = new List<KnownNetwork>();
        var closed = new HashSet<ulong>();
        var rows = new List<NetworkRow>();
        foreach (var gone in _seen.Keys.Where(k => !adapters.Any(a => a.Up && a.Id.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList())
            _seen.Remove(gone);
        foreach (var a in adapters)
        {
            if (a.Luid == 0) continue;   // cannot be named in a rule
            if (!a.Up)
            {
                // Closed before the next network is joined, not a moment after.
                if (MayHaveNeighbours(a)) closed.Add(a.Luid);
                continue;
            }
            if (!MayHaveNeighbours(a)) continue;

            // A router that does not answer for a moment is remembered while the adapter keeps
            // its network and its address. Anything else starts again from "not known".
            _seen.TryGetValue(a.Id, out var s);
            bool same = s != null && s.WindowsId == a.WindowsId && s.Address == a.Address;
            string router = a.Router.Length > 0 ? a.Router : same && a.WindowsId.Length > 0 ? s!.Router : "";
            if (!same || s!.Router != router) _seen[a.Id] = s = new Seen(a.WindowsId, a.Address, router, nowMs);

            long waited = nowMs - s.SinceMs;
            var net = router.Length == 0 ? null
                : known.Find(n => n.Router == router && n.WindowsId == a.WindowsId)
                  ?? known.Where(n => n.Router == router && (n.WindowsId.Length == 0 || a.WindowsId.Length == 0 && waited >= NoIdMs))
                          .OrderBy(n => n.Home).FirstOrDefault();   // in doubt the public one
            string name = CleanName(a.Name);
            if (net == null && router.Length > 0 && waited >= (a.WindowsId.Length > 0 ? SettleMs : NoIdMs))
            {
                net = new KnownNetwork { Id = Guid.NewGuid().ToString("N")[..8], WindowsId = a.WindowsId, Router = router };
                known.Add(net);
                if (known.Count > MaxKnown && known.Where(n => !n.Home && n != net).MinBy(n => n.SeenUtc) is { } oldest) known.Remove(oldest);
                fresh.Add(net);
            }
            if (net != null && (net.SeenUtc.Date != utc.Date || (name.Length > 0 && net.Name != name)))
            {
                net.SeenUtc = utc;
                if (name.Length > 0) net.Name = name;
                changed = true;
            }
            if (net is not { Home: true }) closed.Add(a.Luid);
            if (net == null || rows.All(r => r.Id != net.Id))
                rows.Add(new NetworkRow(net?.Id ?? "", Shown(net?.Name is { Length: > 0 } n ? n : name), true, net?.Home == true,
                                        router.Length > 0 || waited < SettleMs));
        }
        Closed = closed;
        Connected = rows;
        return fresh;
    }

    /// <summary>For the card: the networks connected now, then the homes that are not.</summary>
    public List<NetworkRow> Rows(IEnumerable<KnownNetwork> known) => Connected.Concat(
        known.Where(n => n.Home && Connected.All(r => r.Id != n.Id)).OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
             .Select(n => new NetworkRow(n.Id, Shown(n.Name), false, true, true))).ToList();

    /// <summary>The card's lines. The button's key says what it does and to which network.</summary>
    public static List<SecurityRow> Lines(NetworkView view) => view.Rows.Select(r =>
    {
        var state = !r.Connected ? SecurityState.Optional : r.Home || view.Closed ? SecurityState.Fine : SecurityState.LookAt;
        string text = !r.Connected ? "Home. Not connected now."
            : r.Home ? "Home. Connected, with your usual rules."
            : !view.Closed ? "Public, but not closed."
            : r.Id.Length > 0 ? "Public. Connected, and nobody on it can reach this PC."
            : r.Router ? "Public until GunWall recognises it."
            : "Public. It has no router GunWall can recognise, so it cannot be a home.";
        return new SecurityRow((r.Home ? "public:" : "home:") + r.Id, r.Name, state, text,
                               r.Id.Length == 0 ? "" : r.Home ? "Make it public" : "Make it home");
    }).ToList();

    private static string Shown(string name) => name.Length > 0 ? name : "Network without a name";

    /// <summary>Whoever runs a Wi-Fi chooses its name: no line breaks and no characters that
    /// turn the text around them.</summary>
    internal static string CleanName(string name)
    {
        var s = new string(name.Where(c => !char.IsControl(c) && !char.IsSurrogate(c)
            && char.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator)).ToArray()).Trim();
        return s.Length > MaxName ? s[..MaxName] : s;
    }
}

/// <summary>Reads the adapters and their networks from Windows, off the engine thread: when
/// Windows reports a change, every five seconds until each network is recognised, and every
/// fifteen after that.</summary>
public sealed class NetworkProbe : IDisposable
{
    private const long PollMs = 5_000, SettledPollMs = 15_000;
    private const int RouterWaitMs = 1_500;
    private readonly Action _done;
    private int _running;
    private volatile bool _again, _disposed;
    private long? _polledMs;
    private volatile List<NetworkAdapter>? _latest;

    /// <param name="done">Called on a background thread when <see cref="Latest"/> is new.</param>
    public NetworkProbe(Action done)
    {
        _done = done;
        NetworkChange.NetworkAddressChanged += OnChange;
    }

    public List<NetworkAdapter>? Latest => _latest;

    public void Poll(long nowMs, bool settled)
    {
        if (_polledMs is { } last && nowMs - last < (settled ? SettledPollMs : PollMs)) return;
        _polledMs = nowMs;
        Start();
    }

    private void OnChange(object? sender, EventArgs e) => Start();

    private void Start()
    {
        _again = true;
        Run();
    }

    private void Run()
    {
        if (_disposed || Interlocked.Exchange(ref _running, 1) != 0) return;
        _ = Task.Run(() =>
        {
            try
            {
                while (_again && !_disposed)
                {
                    _again = false;
                    var now = Adapters();
                    // An adapter that changed is closed at once; asking who its router is takes longer.
                    if (_latest is { } before && Merge(before, now) is { } moved)
                    {
                        _latest = moved;
                        _done();
                    }
                    Identify(now);
                    if (_disposed) return;
                    _latest = now;
                    _done();
                }
            }
            catch (Exception ex) { DiagnosticLog.LogException("NetworkProbe", ex); }
            finally { Volatile.Write(ref _running, 0); }
            if (_again) Run();   // a change reported just before the line above
        });
    }

    public void Dispose()
    {
        _disposed = true;
        NetworkChange.NetworkAddressChanged -= OnChange;
    }

    /// <summary>What was known, with "not known" for each adapter that went away, came or changed
    /// its address or router. Null when none did.</summary>
    internal static List<NetworkAdapter>? Merge(List<NetworkAdapter> before, List<NetworkAdapter> now)
    {
        var merged = now.Select(a => before.Find(b => b.Id == a.Id && b.Up == a.Up && b.Address == a.Address && b.Gateway == a.Gateway) ?? a).ToList();
        return merged.Count == before.Count && merged.All(before.Contains) ? null : merged;
    }

    /// <summary>Adds each adapter's router and network. May send an ARP question.</summary>
    internal static void Identify(List<NetworkAdapter> adapters)
    {
        var names = NamesFromWindows();
        var routers = adapters.Select(a => a is { Up: true, Gateway.Length: > 0, HasNeighbours: true }
            ? Task.Run(() => RouterAddress(a.Gateway, a.Address)) : Task.FromResult("")).ToArray();
        Task.WaitAll(routers, RouterWaitMs);   // no answer is "not known", and asked again
        for (int i = 0; i < adapters.Count; i++)
        {
            names.TryGetValue(adapters[i].Id, out var n);
            adapters[i] = adapters[i] with { Router = routers[i].IsCompletedSuccessfully ? routers[i].Result : "", WindowsId = n.Id ?? "", Name = n.Name ?? "" };
        }
    }

    /// <summary>The adapters without their networks: quick, nothing is sent.</summary>
    internal static List<NetworkAdapter> Adapters()
    {
        // Only what carries IP: Windows lists some forty more, one per filter layer of each card.
        var all = NetworkInterface.GetAllNetworkInterfaces().Where(ni =>
            ni.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            && (ni.Supports(NetworkInterfaceComponent.IPv4) || ni.Supports(NetworkInterfaceComponent.IPv6))).ToList();
        var kinds = KindsOf(string.Join(",", all.Select(ni => ni.Id)));
        var list = new List<NetworkAdapter>();
        foreach (var ni in all)
        {
            if (!Guid.TryParse(ni.Id, out var guid)) continue;
            ulong luid = ConvertInterfaceGuidToLuid(guid, out ulong l) == 0 ? l : 0;
            string id = guid.ToString("B").ToUpperInvariant(), address = "", gateway = "";
            bool up = ni.OperationalStatus == OperationalStatus.Up;
            if (up)
                try
                {
                    var p = ni.GetIPProperties();
                    static bool V4(IPAddress? ip) => ip is { AddressFamily: AddressFamily.InterNetwork } && !ip.Equals(IPAddress.Any);
                    address = p.UnicastAddresses.Select(u => u.Address).FirstOrDefault(V4)?.ToString() ?? "";
                    gateway = p.GatewayAddresses.Select(g => g.Address).FirstOrDefault(V4)?.ToString() ?? "";
                }
                catch (NetworkInformationException) { }   // went away meanwhile
            list.Add(new NetworkAdapter(id, luid, kinds.GetValueOrDefault(id, AdapterKind.Unknown), up, address, gateway,
                                        HasNeighbours: ni.GetPhysicalAddress().GetAddressBytes().Length > 0));
        }
        return list;
    }

    // Characteristics of a network adapter's driver key, and NCF_PHYSICAL (netcfgx.h). The answer
    // is the one Get-NetAdapter gives as HardwareInterface.
    private const string AdapterClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
    private const int NCF_PHYSICAL = 0x4;

    private static (string Ids, Dictionary<string, AdapterKind> Map) _kinds = ("", new());

    /// <summary>Read again only when an adapter came or went.</summary>
    private static Dictionary<string, AdapterKind> KindsOf(string ids)
    {
        var known = _kinds;
        if (known.Ids != ids) _kinds = known = (ids, Kinds());
        return known.Map;
    }

    private static Dictionary<string, AdapterKind> Kinds()
    {
        var map = new Dictionary<string, AdapterKind>(StringComparer.OrdinalIgnoreCase);
        using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(AdapterClass);
        foreach (string sub in root?.GetSubKeyNames() ?? Array.Empty<string>())
        {
            try
            {
                using var k = root!.OpenSubKey(sub);
                if (k?.GetValue("NetCfgInstanceId") is string id && k.GetValue("Characteristics") is int c)
                    map[id] = (c & NCF_PHYSICAL) != 0 ? AdapterKind.Physical : AdapterKind.Virtual;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException) { }   // "Properties" is not an adapter
        }
        return map;
    }

    private static string RouterAddress(string gateway, string own)
    {
        static uint Net(string ip) => IPAddress.TryParse(ip, out var a) ? BitConverter.ToUInt32(a.GetAddressBytes()) : 0;
        var mac = new byte[8];
        uint len = (uint)mac.Length;
        // The own address picks the adapter: two networks may both have a 192.168.1.1.
        if (SendARP(Net(gateway), Net(own), mac, ref len) != 0 || len != 6) return "";
        return mac.Take(6).All(b => b == 0) ? "" : BitConverter.ToString(mac, 0, 6);
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint macLength);

    [DllImport("iphlpapi.dll")]
    private static extern uint ConvertInterfaceGuidToLuid(in Guid interfaceGuid, out ulong interfaceLuid);

    // ---- Network List Manager. Methods in the order of netlistmgr.idl (SDK 10.0.26100); the ones
    // after the last one used are left out.
    private static readonly Guid ClsidNetworkListManager = new("dcb00c01-570f-4a9b-8d69-199fdba5723b");

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetworks(int flags);
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetwork(Guid id);
        [return: MarshalAs(UnmanagedType.Interface)] IEnumNetworkConnections GetNetworkConnections();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworkConnections
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum();
        [PreserveSig] int Next(uint count, [MarshalAs(UnmanagedType.Interface)] out INetworkConnection? connection, ref uint fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkConnection
    {
        [return: MarshalAs(UnmanagedType.Interface)] INetwork GetNetwork();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnectedToInternet();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnected();
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName();
        void SetName([MarshalAs(UnmanagedType.BStr)] string name);
        [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.BStr)] string description);
        Guid GetNetworkId();
    }

    /// <summary>Adapter id to network id and name. Empty when Windows does not answer.</summary>
    private static Dictionary<string, (string Id, string Name)> NamesFromWindows()
    {
        var map = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Type.GetTypeFromCLSID(ClsidNetworkListManager) is not { } t || Activator.CreateInstance(t) is not INetworkListManager list) return map;
            var all = list.GetNetworkConnections();
            uint got = 0;
            while (all.Next(1, out var c, ref got) == 0 && c != null)
            {
                try
                {
                    var n = c.GetNetwork();
                    map[c.GetAdapterId().ToString("B")] = (n.GetNetworkId().ToString("N"), n.GetName() ?? "");
                }
                catch (COMException) { }   // that connection went away meanwhile
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException) { NamesError = $"0x{ex.HResult:X8}"; return map; }
        NamesError = "";
        return map;
    }

    /// <summary>Why Windows named no network, for the diagnostics.</summary>
    public static string NamesError { get; private set; } = "";
}
