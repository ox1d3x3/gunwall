using System.Runtime.InteropServices;
using System.Text;
using static GunWall.Services.Wfp.WfpEvents;

namespace GunWall.Services.Wfp;

/// <summary>
/// Subscribes to kernel network events so GunWall is told about every filtered
/// connection the instant it happens — the event-driven detection that replaces
/// table polling. Raises <see cref="ConnectionEvent"/> for each event on a
/// background (kernel-supplied) thread; the UI marshals to its own thread.
///
/// Safety model:
///  - The delegate is pinned via a field reference so the GC can't collect it
///    while the kernel holds a pointer to it.
///  - The callback is wrapped in try/catch and does the minimum work, because
///    throwing from a kernel callback would crash the process.
///  - If subscription fails for any reason, <see cref="Start"/> returns false
///    and the caller keeps using poll-based detection — no crash, no regression.
/// </summary>
public sealed class NetEventMonitor : IDisposable
{
    /// <param name="Dropped">The kernel's verdict; null when the event is neither a drop
    /// nor an allow.</param>
    public sealed record Event(
        string AppPath, string Protocol, string RemoteAddress, int RemotePort,
        int LocalPort, bool? Dropped);

    /// <summary>Raised for each kernel network event (background thread).</summary>
    public event Action<Event>? ConnectionEvent;

    private readonly IntPtr _engine;
    private IntPtr _subHandle = IntPtr.Zero;
    private FwpmNetEventCallback1? _callback; // kept alive deliberately
    private GCHandle _callbackHandle;
    private bool _running;

    public bool IsRunning => _running;

    public NetEventMonitor(IntPtr engineHandle) => _engine = engineHandle;

    /// <summary>
    /// Enables collection and subscribes. Returns true on success; false means
    /// the caller should keep polling. Never throws.
    /// </summary>
    public bool Start()
    {
        if (_running) return true;
        try
        {
            // STEP 1: turn on net-event collection (FWP_UINT32 = 1).
            var on = new FWP_VALUE0 { type = 3 /*FWP_UINT32*/, value = 1 };
            uint collect = FwpmEngineSetOption0(_engine, FWPM_ENGINE_COLLECT_NET_EVENTS, ref on);

            // STEP 2 (the piece that was missing): tell the engine WHICH event
            // classes to collect. Drops are collected by default; we add allow,
            // inbound multicast/broadcast, and port-scan drops so detection sees
            // essentially every connection — system services included. Without
            // this mask, subscribers receive almost nothing and no popups fire.
            uint mask = FWPM_NET_EVENT_KEYWORD_CLASSIFY_ALLOW
                      | FWPM_NET_EVENT_KEYWORD_INBOUND_MCAST
                      | FWPM_NET_EVENT_KEYWORD_INBOUND_BCAST
                      | FWPM_NET_EVENT_KEYWORD_CAPABILITY_DROP
                      | FWPM_NET_EVENT_KEYWORD_PORT_SCANNING_DROP;
            var maskVal = new FWP_VALUE0 { type = 3, value = mask };
            uint keywords = FwpmEngineSetOption0(_engine, FWPM_ENGINE_NET_EVENT_MATCH_ANY_KEYWORDS, ref maskVal);
            if (collect != 0 || keywords != 0)
                DiagnosticLog.Log($"Kernel events: Windows refused a setting (collect 0x{collect:X8}, keywords 0x{keywords:X8}) - allowed connections may be missing from the Packet log.");

            _callback = OnKernelEvent;                  // keep a strong ref
            _callbackHandle = GCHandle.Alloc(_callback); // pin against GC

            var sub = new FWPM_NET_EVENT_SUBSCRIPTION0
            {
                enumTemplate = IntPtr.Zero, // null = all events
                flags = 0,
                sessionKey = Guid.Empty
            };

            uint r = FwpmNetEventSubscribe1(_engine, ref sub, _callback, IntPtr.Zero, out _subHandle);
            if (r != 0)
            {
                Cleanup();
                DiagnosticLog.Log($"Kernel events: Windows refused the subscription (0x{r:X8}) - detection uses the connection table only.");
                return false;
            }

            _running = true;
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"NetEventMonitor.Start error: {ex.Message}");
            Cleanup();
            return false;
        }
    }

    // Invoked by the kernel for each event. Must be fast and must never throw.
    private void OnKernelEvent(IntPtr context, IntPtr eventPtr)
    {
        try
        {
            if (Read(eventPtr) is { } e) ConnectionEvent?.Invoke(e);
        }
        catch
        {
            // Swallow everything — a throw here would tear down the process.
        }
    }

    /// <summary>One FWPM_NET_EVENT2, or null when it names no program.
    ///
    /// Only the header and the type behind it are read. The payload pointer after the
    /// type is never followed: a wrong assumption there would crash the process, while a
    /// wrong number here is only a wrong number.</summary>
    internal static Event? Read(IntPtr eventPtr)
    {
        if (eventPtr == IntPtr.Zero) return null;
        var h = Marshal.PtrToStructure<FWPM_NET_EVENT_HEADER2>(eventPtr);
        if ((h.flags & FWPM_NET_EVENT_FLAG_APP_ID_SET) == 0) return null;   // the pointer is only valid with it
        string appPath = ReadAppId(h.appId);
        if (string.IsNullOrEmpty(appPath)) return null;

        string proto = h.ipProtocol switch { 6 => "TCP", 17 => "UDP", 1 or 58 => "ICMP", _ => "IP" };
        const uint known = FWPM_NET_EVENT_FLAG_REMOTE_ADDR_SET | FWPM_NET_EVENT_FLAG_IP_VERSION_SET;
        string remote = (h.flags & known) == known ? FormatAddress(h.ipVersion, h.remoteAddr) : "";
        uint type = unchecked((uint)Marshal.ReadInt32(eventPtr, Marshal.SizeOf<FWPM_NET_EVENT_HEADER2>()));
        int local = (h.flags & FWPM_NET_EVENT_FLAG_LOCAL_PORT_SET) != 0 ? h.localPort : 0;
        return new Event(NtToDosPath(appPath), proto, remote, h.remotePort, local, Verdict(type));
    }

    /// <summary>The KERNEL's verdict: dropped, allowed, or null for every other type.
    /// Until 0.99.257 the type was read 88 bytes into the event, inside the header
    /// (it is at 104, and was at 144 in the older layout), so it was not a verdict.</summary>
    private static bool? Verdict(uint type) => type switch
    {
        FWPM_NET_EVENT_TYPE_CLASSIFY_DROP or FWPM_NET_EVENT_TYPE_IPSEC_KERNEL_DROP
            or FWPM_NET_EVENT_TYPE_IPSEC_DOSP_DROP or FWPM_NET_EVENT_TYPE_CAPABILITY_DROP
            or FWPM_NET_EVENT_TYPE_CLASSIFY_DROP_MAC => true,
        FWPM_NET_EVENT_TYPE_CLASSIFY_ALLOW or FWPM_NET_EVENT_TYPE_CAPABILITY_ALLOW => false,
        _ => null,
    };

    private static string ReadAppId(FWP_BYTE_BLOB blob)
    {
        // Defensive bounds: a real app-ID path blob is a handful to a few
        // hundred bytes. If size is zero or implausibly large, or the pointer is
        // null, treat it as unreadable rather than dereferencing — this turns a
        // potential access violation into a harmless skip.
        if (blob.data == IntPtr.Zero) return "";
        if (blob.size < 2 || blob.size > 8192) return "";
        try
        {
            int chars = (int)(blob.size / 2);
            string s = Marshal.PtrToStringUni(blob.data, chars) ?? "";
            return s.TrimEnd('\0');
        }
        catch { return ""; }
    }

    /// <summary>The address as text, "" when it is all zero or neither IPv4 nor IPv6. The
    /// version was ignored until 0.99.257: 2606:4700:4700::1111 was shown as 0.71.6.38.</summary>
    private static string FormatAddress(uint version, byte[]? addr)
    {
        if (addr is not { Length: 16 }) return "";
        if (version == FWP_IP_VERSION_V6)
        {
            var ip = new System.Net.IPAddress(addr);
            return ip.Equals(System.Net.IPAddress.IPv6Any) ? "" : ip.ToString();
        }
        if (version != FWP_IP_VERSION_V4 || (addr[0] | addr[1] | addr[2] | addr[3]) == 0) return "";
        return $"{addr[3]}.{addr[2]}.{addr[1]}.{addr[0]}";   // a UINT32 in host order
    }

    // Best-effort NT (\device\harddiskvolumeN\...) -> DOS (C:\...) path mapping
    // so detected apps match the paths used elsewhere in the UI.
    private static Dictionary<string, string> _ntMap = BuildNtMap();
    private static long _ntMapAt = Environment.TickCount64;

    private static string NtToDosPath(string ntPath)
    {
        if (string.IsNullOrEmpty(ntPath)) return ntPath;
        string? path = ToDos(ntPath, _ntMap);
        if (path != null) return path;
        // A drive plugged in since: looked for again, at most every ten seconds (0.99.270).
        if (Environment.TickCount64 - _ntMapAt < 10_000 || !ntPath.StartsWith(@"\device\harddiskvolume", StringComparison.OrdinalIgnoreCase)) return ntPath;
        _ntMapAt = Environment.TickCount64;
        _ntMap = BuildNtMap();
        return ToDos(ntPath, _ntMap) ?? ntPath;
    }

    /// <summary>Null when no drive has it. The name has to end there: HarddiskVolume1 is also the
    /// start of HarddiskVolume12, whose programs were shown as C:2\... (0.99.270).</summary>
    internal static string? ToDos(string ntPath, Dictionary<string, string> drives)
    {
        foreach (var (device, drive) in drives)
            if (ntPath.Length > device.Length && ntPath[device.Length] == '\\' && ntPath.StartsWith(device, StringComparison.OrdinalIgnoreCase))
                return drive + ntPath[device.Length..];
        return null;
    }

    private static Dictionary<string, string> BuildNtMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            for (char c = 'A'; c <= 'Z'; c++)
            {
                string drive = c + ":";
                var sb = new StringBuilder(1024);
                if (WfpNative.QueryDosDeviceW(drive, sb, (uint)sb.Capacity) != 0)
                    map[sb.ToString()] = drive;
            }
        }
        catch { /* mapping best-effort */ }
        return map;
    }

    private void Cleanup()
    {
        if (_subHandle != IntPtr.Zero)
        {
            try { FwpmNetEventUnsubscribe0(_engine, _subHandle); } catch { }
            _subHandle = IntPtr.Zero;
            // Windows keeps the setting, also across a restart; 0 is its default. Left on,
            // it would go on recording every allowed connection for nobody (0.99.257).
            try
            {
                var none = new FWP_VALUE0 { type = 3, value = 0 };
                FwpmEngineSetOption0(_engine, FWPM_ENGINE_NET_EVENT_MATCH_ANY_KEYWORDS, ref none);
            }
            catch { }
        }
        if (_callbackHandle.IsAllocated) _callbackHandle.Free();
        _callback = null;
        _running = false;
    }

    public void Dispose() => Cleanup();
}
