using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using static GunWall.Services.Wfp.WfpNative;

namespace GunWall.Services.Wfp;

/// <summary>
/// Thrown when an underlying WFP API call returns a non-zero status code.
/// </summary>
public sealed class WfpException : Exception
{
    public uint Code { get; }
    public WfpException(string operation, uint code)
        : base($"WFP operation '{operation}' failed with code 0x{code:X8} ({code}).")
    {
        Code = code;
    }
}

/// <summary>
/// Managed facade over the Windows Filtering Platform.
///
/// Design notes:
///  - We operate a single, persistent sublayer owned by GunWall.
///  - Default policy is ALLOW-ALL (blacklist model): only apps the user
///    explicitly blocks receive BLOCK filters. This avoids accidentally
///    cutting off the user's internet — friendlier than a whitelist default.
///  - Lockdown mode adds higher-weight, condition-less BLOCK filters that
///    override per-app rules until disabled.
///  - Filters outlive the process (they survive app close and crash) but are
///    NOT persistent, so a reboot clears them - see FilterFlags below. Only the
///    sublayer is persistent. Removing filters requires either deleting by the
///    stored filter IDs or tearing down the sublayer.
/// </summary>
public sealed class WfpEngine : IDisposable
{
    // Stable identity for GunWall's sublayer. Generated once for this app;
    // never reuse another product's GUID.
    private static readonly Guid SublayerKey = new("8f1d2b40-7c3e-4a51-9d6f-2a8c5e1b9f00");

    /// <summary>
    /// Filters are NOT persistent, deliberately.
    ///
    /// They were, and it made an orphan permanent. On 2026-09-12 four
    /// "GunWall Block Default" filters - no conditions, so matching everything,
    /// action BLOCK, flagged PERSISTENT and CLEAR_ACTION_RIGHT - sat in the
    /// sublayer with ids the profile had lost. With protection on the app permits
    /// outrank them and traffic flows; with protection off the permits go and
    /// those four are all that is left, so the machine has no network. Persistent
    /// meant a reboot did not clear it and veto meant nothing else could override
    /// it.
    ///
    /// Removal alone could not fix that, because removal depends on knowing the
    /// ids: FindAllSublayerFilterIds then parsed `netsh wfp show filters`, and that
    /// output was shown to list 4 filters at a moment the kernel confirmed 144
    /// live. An enumeration that sees 3% of its own filters cannot be the only
    /// thing standing between a user and a dead network.
    ///
    /// Without PERSISTENT, a reboot always clears everything GunWall installed,
    /// whether or not GunWall can still name it. That is the recovery path
    /// ROADMAP.md requires before boot-time filtering exists at all - and this
    /// flag was shipping boot-time filtering without it.
    ///
    /// The cost is real and documented: nothing is enforced between boot and the
    /// moment GunWall starts. `Run at startup` narrows that window.
    /// </summary>
    private const uint FilterFlags = 0;   // not FWPM_FILTER_FLAG_PERSISTENT

    private const ushort SublayerWeight = 0x8000; // mid-high so we sit above default
    // Weights map to the documented WFP hierarchy: highest wins. Infrastructure
    // permits MUST outrank the block-all default, or DNS/DHCP/IPv6 break.
    private const byte InfraPermitWeight = FW_WEIGHT_HIGHEST_IMPORTANT; // 0x0F
    private const byte AppPermitWeight = FW_WEIGHT_RULE_USER;           // 0x0B
    private const byte AppBlockWeight = FW_WEIGHT_RULE_USER_BLOCK;      // 0x0C (beats permit)
    private const byte NetworkPermitWeight = 0x0D;                      // beats a block, never lockdown
    private const byte StrictBaseWeight = FW_WEIGHT_LOWEST;            // 0x08 (block-all default)
    private const byte LockdownWeight = FW_WEIGHT_HIGHEST;            // 0x0E (beats app rules)

    private IntPtr _engine = IntPtr.Zero;
    private bool _initialized;

    public bool IsInitialized => _initialized;

    /// <summary>The open WFP engine handle (for net-event subscription). Zero if not initialized.</summary>
    public IntPtr EngineHandle => _engine;

    /// <summary>
    /// Opens the WFP engine and ensures our persistent sublayer exists.
    /// Safe to call multiple times.
    /// </summary>
    public void Initialize()
    {
        if (_initialized) return;

        uint r = FwpmEngineOpen0(null, RPC_C_AUTHN_WINNT, IntPtr.Zero, IntPtr.Zero, out _engine);
        if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmEngineOpen0), r);

        EnsureSublayer();
        _initialized = true;
    }

    private void EnsureSublayer()
    {
        var sublayer = new FWPM_SUBLAYER0
        {
            subLayerKey = SublayerKey,
            displayData = new FWPM_DISPLAY_DATA0
            {
                name = "GunWall",
                description = "GunWall firewall sublayer"
            },
            flags = (ushort)FWPM_SUBLAYER_FLAG_PERSISTENT,
            providerKey = IntPtr.Zero,
            providerData = default,
            weight = SublayerWeight
        };

        uint r = FwpmSubLayerAdd0(_engine, ref sublayer, IntPtr.Zero);
        // FWP_E_ALREADY_EXISTS (0x80320009) is fine — sublayer persists across runs.
        const uint FWP_E_ALREADY_EXISTS = 0x80320009;
        if (r != ERROR_SUCCESS && r != FWP_E_ALREADY_EXISTS)
            throw new WfpException(nameof(FwpmSubLayerAdd0), r);
    }

    /// <summary>
    /// Whether protection is on (0.99.264). While it is off, no method that installs a rule
    /// does anything: until then the switch only took out what was there, and every block
    /// made afterwards was in force. Asked here, where no caller can forget it. Not asked by
    /// lockdown, which is a switch of its own, nor by strict mode, which turns protection on.
    /// </summary>
    public Func<bool> ProtectionOn { get; set; } = () => true;

    /// <summary>
    /// Blocks all network traffic (in and out, IPv4 and IPv6) for the given
    /// executable. Returns the list of created filter IDs so the caller can
    /// remove them later. The app path must be a normal file path
    /// (e.g. C:\Program Files\App\app.exe).
    /// </summary>
    public List<ulong> BlockApplication(string exePath) =>
        AddAppFilters(exePath, FWP_ACTION_BLOCK, AppBlockWeight, "Block");

    /// <summary>
    /// Permits all traffic for an executable (used by strict mode to punch a
    /// hole through the base block). Returns the created filter IDs.
    /// </summary>
    public List<ulong> PermitApplication(string exePath) =>
        AddAppFilters(exePath, FWP_ACTION_PERMIT, AppPermitWeight, "Allow");

    /// <summary>
    /// Blocks an application in ONE direction only — outbound (connect layers)
    /// or inbound (accept layers), across IPv4/IPv6 and their transport layers.
    /// Lets a user, say, block an app's incoming connections while leaving its
    /// outbound traffic alone. Fault-tolerant per layer.
    /// </summary>
    public List<ulong> BlockApplicationDirectional(string exePath, bool outbound)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        EnsureReady();
        if (string.IsNullOrWhiteSpace(exePath))
            throw new ArgumentException("Executable path is required.", nameof(exePath));

        var layers = outbound
            ? new[] { FWPM_LAYER_ALE_AUTH_CONNECT_V4, FWPM_LAYER_ALE_AUTH_CONNECT_V6,
                      FWPM_LAYER_OUTBOUND_TRANSPORT_V4, FWPM_LAYER_OUTBOUND_TRANSPORT_V6 }
            : new[] { FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6,
                      FWPM_LAYER_INBOUND_TRANSPORT_V4, FWPM_LAYER_INBOUND_TRANSPORT_V6 };

        IntPtr appIdPtr = GetAppId(exePath, out FWP_BYTE_BLOB blob);
        try
        {
            var ids = new List<ulong>(4);
            string dir = outbound ? "outbound" : "inbound";
            foreach (var layer in layers)
            {
                try
                {
                    ids.Add(AddAppFilter(layer, blob, AppBlockWeight, FWP_ACTION_BLOCK,
                        $"Block {dir} {Path.GetFileName(exePath)}"));
                }
                catch (WfpException ex)
                {
                    System.Diagnostics.Debug.WriteLine($"directional filter skipped: 0x{ex.Code:X8}");
                }
            }
            return ids;
        }
        finally { FreeAppId(appIdPtr); }
    }

    private List<ulong> AddAppFilters(string exePath, uint action, byte weight, string verb)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        EnsureReady();
        if (string.IsNullOrWhiteSpace(exePath))
            throw new ArgumentException("Executable path is required.", nameof(exePath));

        IntPtr appIdPtr = GetAppId(exePath, out FWP_BYTE_BLOB blob);
        try
        {
            var ids = new List<ulong>(8);
            foreach (var layer in AllAppLayers())
            {
                // Per-layer tolerance: the transport/ICMP layers may reject an
                // app-id condition on some Windows builds. If a layer refuses,
                // skip it rather than aborting — the ALE layers still apply, so
                // TCP control is never lost.
                try
                {
                    ids.Add(AddAppFilter(layer, blob, weight, action,
                        $"{verb} {Path.GetFileName(exePath)}"));
                }
                catch (WfpException ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"app filter skipped on a layer: 0x{ex.Code:X8}");
                }
            }
            return ids;
        }
        finally
        {
            FreeAppId(appIdPtr);
        }
    }

    // Infrastructure ranges that MUST stay reachable for the network to work:
    // loopback, DHCP, link-local, private LANs, CGNAT, multicast/broadcast.
    // Without permitting these, "block everything" also blocks DNS, DHCP renewal
    // and local network discovery — i.e. it kills the internet. (IPv4 here;
    // loopback + IPv6 link-local are handled by the loopback flag + ICMPv6.)
    private static readonly (string Cidr, byte Prefix)[] InfraV4 =
    {
        ("0.0.0.0", 8),       // this network / DHCP
        ("10.0.0.0", 8),      // private
        ("100.64.0.0", 10),   // CGNAT
        ("127.0.0.0", 8),     // loopback
        ("169.254.0.0", 16),  // link-local
        ("172.16.0.0", 12),   // private
        ("192.168.0.0", 16),  // private
        ("224.0.0.0", 4),     // multicast
        ("240.0.0.0", 4),     // reserved/broadcast
        ("255.255.255.255", 32),
    };

    /// <summary>
    /// Engages strict (whitelist) mode the correct way, inside a single WFP
    /// transaction so the whole rule set is applied atomically (all-or-nothing,
    /// no half-applied state that could wedge the network):
    ///   1. Permit loopback (flag-based) at highest importance.
    ///   2. Permit core infrastructure ranges (DHCP/LAN/multicast) so the
    ///      network keeps functioning.
    ///   3. Permit DNS (port 53) so name resolution works for allowed apps.
    ///   4. Add a block-all default at the LOWEST weight.
    /// Each individual permit is best-effort: if one optional permit can't be
    /// added on a given OS, we log and continue rather than abort the takeover.
    /// The block-all is mandatory — if it fails, the whole transaction aborts.
    /// Returns every created filter ID for clean teardown.
    /// </summary>
    public List<ulong> EngageStrictMode()
    {
        EnsureReady();
        var ids = new List<ulong>(16);

        uint tb = FwpmTransactionBegin0(_engine, 0);
        if (tb != ERROR_SUCCESS) throw new WfpException(nameof(FwpmTransactionBegin0), tb);

        try
        {
            // 1) Loopback always permitted (covers localhost IPC). This uses the
            //    loopback condition FLAG, which marshals reliably on all builds.
            foreach (var layer in AllAppLayers())
                TryAdd(ids, () => AddLoopbackPermitFilter(layer));

            // 2) Block-all default at lowest weight. The four ALE layers are
            //    mandatory (core TCP control); the transport layers are best-
            //    effort so an OS that rejects a condition-less block there can't
            //    abort the whole takeover.
            foreach (var layer in AllAppLayers())
            {
                bool mandatory =
                    layer == FWPM_LAYER_ALE_AUTH_CONNECT_V4 ||
                    layer == FWPM_LAYER_ALE_AUTH_CONNECT_V6 ||
                    layer == FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4 ||
                    layer == FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6;

                if (mandatory)
                    ids.Add(AddGlobalBlockFilter(layer, StrictBaseWeight, "GunWall Block Default"));
                else
                    TryAdd(ids, () => AddGlobalBlockFilter(layer, StrictBaseWeight, "GunWall Block Default"));
            }

            uint tc = FwpmTransactionCommit0(_engine);
            if (tc != ERROR_SUCCESS) throw new WfpException(nameof(FwpmTransactionCommit0), tc);
        }
        catch
        {
            FwpmTransactionAbort0(_engine);
            throw;
        }

        return ids;
    }

    /// <summary>
    /// Returns the system executables that must keep network access for the
    /// connection itself to function (DNS, DHCP, etc.). These are permitted by
    /// app-ID, which marshals reliably, instead of by fragile address/port
    /// filters. The caller permits each one after engaging strict mode.
    /// </summary>
    public static IEnumerable<string> CoreSystemApps()
    {
        string sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        // svchost hosts the DNS client and DHCP services; lsass/services are core.
        foreach (var name in new[] { "svchost.exe", "services.exe", "lsass.exe", "dnscache.exe" })
        {
            string p = System.IO.Path.Combine(sys32, name);
            if (System.IO.File.Exists(p)) yield return p;
        }
    }

    /// <summary>
    /// Adds an optional filter, swallowing failures so one unsupported permit
    /// doesn't abort the whole takeover.
    /// </summary>
    // Distinct optional-filter failures already reported, so a layer this build
    // doesn't expose is logged once rather than on every rule application.
    private static readonly HashSet<string> _reportedSkips = new();

    private static void TryAdd(List<ulong> ids, Func<ulong> add)
    {
        try { ids.Add(add()); }
        catch (WfpException ex)
        {
            System.Diagnostics.Debug.WriteLine($"optional filter skipped: {ex.Message}");
            // Route to diagnostics too: a silently skipped filter used to be
            // invisible in Release builds, which hides both unsupported layers
            // and genuinely wrong layer GUIDs.
            bool first;
            lock (_reportedSkips) first = _reportedSkips.Add(ex.Message);
            if (first)
                GunWall.Services.DiagnosticLog.Log($"WFP optional filter skipped: {ex.Message}");
        }
    }

    // ==================== filter integrity ====================

    /// <summary>How a set of expected filters compares with what the kernel holds.</summary>
    public readonly record struct IntegrityReport(int Expected, int Present, int Missing)
    {
        public bool Intact => Missing == 0;
        public string Summary => Expected == 0
            ? "no filters to check"
            : Intact ? $"{Present}/{Expected} filters present"
                     : $"{Missing} of {Expected} filters MISSING";
    }

    /// <summary>
    /// Asks the kernel whether each filter GunWall believes it installed is
    /// still there.
    ///
    /// Nothing prevents a process with administrator rights from deleting these
    /// - GunWall runs elevated as the user, not as the system, so any access
    /// control strong enough to stop such a process would equally lock GunWall
    /// out of its own objects. What this does instead is remove the silence:
    /// filters that disappear are noticed, reported and put back, so tampering
    /// costs an attacker a visible alert and a few seconds of effect rather
    /// than the whole firewall.
    /// </summary>
    /// <summary>
    /// Whether a lookup result means the filter is genuinely gone.
    ///
    /// Only the kernel saying "no such filter" counts. Any other error is a
    /// failure on our side - a busy engine, a transient fault - and treating it
    /// as removal would raise a tampering alarm at the first hiccup and then
    /// rebuild filtering for no reason. The bias is deliberately toward missing
    /// real tampering rather than inventing it.
    /// </summary>
    public static bool IndicatesRemoved(uint filterLookupResult) =>
        filterLookupResult == FWP_E_FILTER_NOT_FOUND;

    public IntegrityReport CheckFilters(IEnumerable<ulong> expected)
    {
        EnsureReady();
        int total = 0, present = 0;
        foreach (ulong id in expected)
        {
            if (id == 0) continue;
            total++;
            IntPtr p = IntPtr.Zero;
            try
            {
                uint r = FwpmFilterGetById0(_engine, id, out p);
                // A filter by that number outside GunWall's sublayer is not ours: ids
                // are reissued every boot, so a saved one can name another program's
                // filter (trap 2.44). For GunWall's purposes its own filter is gone.
                if (!IndicatesRemoved(r) && !IsForeign(r, p)) present++;
            }
            catch { present++; }   // our own failure is never evidence of tampering
            finally { if (p != IntPtr.Zero) { try { FwpmFreeMemory0(ref p); } catch { } } }
        }
        return new IntegrityReport(total, present, total - present);
    }

    /// <summary>
    /// The ids from <paramref name="expected"/> that the kernel no longer has.
    /// Same rule as <see cref="CheckFilters"/>: GunWall's own failure to query a
    /// filter is never evidence that it is gone, so it is not reported missing.
    /// Used to prune reactive filters, which cannot be rebuilt from the store
    /// because the store keeps only their ids.
    /// </summary>
    public HashSet<ulong> MissingFilterIds(IEnumerable<ulong> expected)
    {
        EnsureReady();
        var missing = new HashSet<ulong>();
        foreach (ulong id in expected)
        {
            if (id == 0) continue;
            IntPtr p = IntPtr.Zero;
            try
            {
                uint r = FwpmFilterGetById0(_engine, id, out p);
                if (IndicatesRemoved(r) || IsForeign(r, p)) missing.Add(id);
            }
            catch { }
            finally { if (p != IntPtr.Zero) { try { FwpmFreeMemory0(ref p); } catch { } } }
        }
        return missing;
    }

    /// <summary>
    /// Confirms GunWall can still remove its own filtering, which is the escape
    /// hatch every other safeguard depends on. Adds a throwaway permit filter,
    /// deletes it, and reports whether both halves worked - so the recovery path
    /// is known to work rather than assumed.
    /// </summary>
    public bool VerifyRecoveryPath(out string detail)
    {
        detail = "";
        try
        {
            EnsureReady();
            var probe = new FWPM_FILTER0
            {
                layerKey = FWPM_LAYER_ALE_AUTH_CONNECT_V4,
                subLayerKey = SublayerKey,
                flags = 0,                      // never persistent
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = 0 },
                numFilterConditions = 0,
                filterCondition = IntPtr.Zero,
                action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                displayData = new FWPM_DISPLAY_DATA0
                { name = "GunWall recovery probe", description = "Temporary self-test filter" }
            };
            uint r = FwpmFilterAdd0(_engine, ref probe, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) { detail = $"could not add a filter (0x{r:X8})"; return false; }

            uint d = FwpmFilterDeleteById0(_engine, id);
            if (d != ERROR_SUCCESS) { detail = $"could not delete a filter (0x{d:X8})"; return false; }

            IntPtr gone = IntPtr.Zero;
            uint g = FwpmFilterGetById0(_engine, id, out gone);
            if (gone != IntPtr.Zero) { try { FwpmFreeMemory0(ref gone); } catch { } }
            if (g != FWP_E_FILTER_NOT_FOUND)
            { detail = $"a deleted filter still resolves (0x{g:X8})"; return false; }

            detail = "add, delete and confirm all succeeded";
            return true;
        }
        catch (Exception ex) { detail = ex.Message; return false; }
    }

    // ==================== §12: kernel layer self-test ====================

    /// <summary>Result of probing one WFP layer.</summary>
    public readonly record struct LayerProbe(string Name, bool Supported, uint ErrorCode)
    {
        public string Detail => Supported
            ? "accepted"
            : $"rejected (0x{ErrorCode:X8}{(ErrorCode == 0x80320003 ? ", filter not found" : "")})";
    }

    /// <summary>Every layer GunWall can install filters on, with the feature
    /// each one backs — so a probe failure names something meaningful.</summary>
    private static (string Name, Guid Layer)[] ProbeLayers() => new[]
    {
        ("Outbound connections (IPv4)",        FWPM_LAYER_ALE_AUTH_CONNECT_V4),
        ("Outbound connections (IPv6)",        FWPM_LAYER_ALE_AUTH_CONNECT_V6),
        ("Inbound connections (IPv4)",         FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4),
        ("Inbound connections (IPv6)",         FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6),
        ("Listening sockets (IPv4)",           FWPM_LAYER_ALE_AUTH_LISTEN_V4),
        ("Listening sockets (IPv6)",           FWPM_LAYER_ALE_AUTH_LISTEN_V6),
        ("Outbound transport (IPv4)",          FWPM_LAYER_OUTBOUND_TRANSPORT_V4),
        ("Outbound transport (IPv6)",          FWPM_LAYER_OUTBOUND_TRANSPORT_V6),
        ("Inbound transport (IPv4)",           FWPM_LAYER_INBOUND_TRANSPORT_V4),
        ("Inbound transport (IPv6)",           FWPM_LAYER_INBOUND_TRANSPORT_V6),
        ("ICMP errors (IPv4)",                 FWPM_LAYER_OUTBOUND_ICMP_ERROR_V4),
        ("ICMP errors (IPv6)",                 FWPM_LAYER_OUTBOUND_ICMP_ERROR_V6),
        ("Routed/transit traffic (IPv4)",      FWPM_LAYER_IPFORWARD_V4),
        ("Routed/transit traffic (IPv6)",      FWPM_LAYER_IPFORWARD_V6),
        ("Local port binding (IPv4)",          FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V4),
        ("Local port binding (IPv6)",          FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V6),
    };

    /// <summary>
    /// Probes every layer to confirm this Windows build accepts it, by adding a
    /// filter and immediately deleting it.
    ///
    /// The probe is deliberately incapable of affecting traffic:
    ///   - action PERMIT, so it can never block anything;
    ///   - weight 0, below GunWall's lowest real weight (FW_WEIGHT_LOWEST), so
    ///     it loses to every existing filter and can never weaken a block;
    ///   - NOT persistent, so a crash mid-probe cannot leave it behind;
    ///   - deleted immediately, so it exists for well under a millisecond.
    ///
    /// Conditions are deliberately omitted: every layer accepts a
    /// condition-less filter, so a failure means the LAYER was rejected rather
    /// than an unsupported condition — which is exactly what we're testing.
    /// </summary>
    public List<LayerProbe> VerifyLayers()
    {
        var results = new List<LayerProbe>(16);
        EnsureReady();

        foreach (var (name, layer) in ProbeLayers())
        {
            ulong id = 0;
            uint addResult;
            try
            {
                var probe = new FWPM_FILTER0
                {
                    layerKey = layer,
                    subLayerKey = SublayerKey,
                    flags = 0,                        // never persistent
                    weight = new FWP_VALUE0 { type = FWP_UINT8, value = 0 },
                    numFilterConditions = 0,
                    filterCondition = IntPtr.Zero,
                    action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                    displayData = new FWPM_DISPLAY_DATA0
                    { name = "GunWall layer probe", description = "Temporary self-test filter" }
                };
                addResult = FwpmFilterAdd0(_engine, ref probe, IntPtr.Zero, out id);
            }
            catch (Exception ex)
            {
                DiagnosticLogSafe($"Layer probe threw for {name}: {ex.Message}");
                results.Add(new LayerProbe(name, false, 0));
                continue;
            }

            if (addResult == ERROR_SUCCESS)
            {
                try { FwpmFilterDeleteById0(_engine, id); } catch { }
                results.Add(new LayerProbe(name, true, 0));
            }
            else
            {
                results.Add(new LayerProbe(name, false, addResult));
            }
        }

        foreach (var (name, layer, field, match, vtype, val) in ProbeConditions())
            results.Add(ProbeCondition(name, layer, field, match, vtype, val));

        int ok = results.Count(r => r.Supported);
        DiagnosticLogSafe($"Kernel self-test: {ok}/{results.Count} layers and conditions accepted.");
        foreach (var r in results.Where(r => !r.Supported))
            DiagnosticLogSafe($"  layer NOT supported: {r.Name} - {r.Detail}");

        return results;
    }

    /// <summary>
    /// Condition fields to probe, each paired with a layer it is valid on.
    /// A layer probe cannot catch a wrong CONDITION GUID - the filter simply
    /// fails (or worse, silently matches the wrong field) - so these are
    /// probed separately with a real condition attached.
    /// </summary>
    private static (string Name, Guid Layer, Guid Field, uint MatchType, uint ValueType, ulong Value)[] ProbeConditions() => new[]
    {
        ("Condition: remote address", FWPM_LAYER_ALE_AUTH_CONNECT_V4,      FWPM_CONDITION_IP_REMOTE_ADDRESS, FWP_MATCH_EQUAL, FWP_UINT32, 0x08080808UL),
        ("Condition: remote port",    FWPM_LAYER_ALE_AUTH_CONNECT_V4,      FWPM_CONDITION_IP_REMOTE_PORT,    FWP_MATCH_EQUAL, FWP_UINT16, 443UL),
        ("Condition: local port",     FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4,  FWPM_CONDITION_IP_LOCAL_PORT,     FWP_MATCH_EQUAL, FWP_UINT16, 443UL),
        ("Condition: protocol",       FWPM_LAYER_ALE_AUTH_CONNECT_V4,      FWPM_CONDITION_IP_PROTOCOL,       FWP_MATCH_EQUAL, FWP_UINT8,  6UL),
        ("Condition: packet flags",   FWPM_LAYER_ALE_AUTH_CONNECT_V4,      FWPM_CONDITION_FLAGS,             FWP_MATCH_FLAGS_NONE_SET, FWP_UINT32, 0UL),
        ("Condition: ICMP type",      FWPM_LAYER_OUTBOUND_ICMP_ERROR_V4,   FWPM_CONDITION_ICMP_TYPE,         FWP_MATCH_EQUAL, FWP_UINT16, 3UL),
    };

    /// <summary>Probes one condition field by installing a filter that uses it
    /// (same safety model as the layer probe: permit, weight 0, non-persistent,
    /// deleted immediately).</summary>
    private LayerProbe ProbeCondition(string name, Guid layer, Guid field, uint matchType, uint valueType, ulong value)
    {
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condPtr = Marshal.AllocHGlobal(condSize);
        try
        {
            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = field,
                matchType = matchType,
                conditionValue = new FWP_CONDITION_VALUE0 { type = valueType, value = value }
            };
            Marshal.StructureToPtr(cond, condPtr, false);

            var probe = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = 0,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = 0 },
                numFilterConditions = 1,
                filterCondition = condPtr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                displayData = new FWPM_DISPLAY_DATA0
                { name = "GunWall condition probe", description = "Temporary self-test filter" }
            };
            uint r = FwpmFilterAdd0(_engine, ref probe, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) return new LayerProbe(name, false, r);
            try { FwpmFilterDeleteById0(_engine, id); } catch { }
            return new LayerProbe(name, true, 0);
        }
        catch (Exception ex)
        {
            DiagnosticLogSafe($"Condition probe threw for {name}: {ex.Message}");
            return new LayerProbe(name, false, 0);
        }
        finally { Marshal.FreeHGlobal(condPtr); }
    }

    private static void DiagnosticLogSafe(string msg)
    {
        try { GunWall.Services.DiagnosticLog.Log(msg); } catch { }
    }

    /// <summary>Distinct optional-filter failures seen this session (diagnostics).</summary>
    public static string[] SkippedFilterReasons()
    {
        lock (_reportedSkips) return _reportedSkips.ToArray();
    }

    /// <summary>
    /// Engages lockdown: condition-less BLOCK filters that outrank per-app rules
    /// (but NOT the infrastructure permits, so the machine doesn't hard-lock the
    /// local stack). Returns their filter IDs.
    /// </summary>
    public List<ulong> EngageLockdown()
    {
        EnsureReady();
        var ids = new List<ulong>(24);
        // Its own loopback permits (0.99.264): strict mode's are not there with protection off,
        // and programs that talk to themselves on this PC would break.
        foreach (var layer in AllAppLayers())
            TryAdd(ids, () => AddLoopbackPermitFilter(layer));
        foreach (var layer in AllAppLayers())
            TryAdd(ids, () => AddGlobalBlockFilter(layer, LockdownWeight, "GunWall Lockdown"));
        // Traffic merely ROUTED through this machine never reaches the ALE
        // layers, so without these a VM bridge or mesh-VPN peer could still
        // transit the PC during lockdown. Fault-tolerant: skipped where the
        // forwarding layers aren't exposed.
        TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_IPFORWARD_V4, LockdownWeight, "GunWall Lockdown: forwarding"));
        TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_IPFORWARD_V6, LockdownWeight, "GunWall Lockdown: forwarding"));
        return ids;
    }

    /// <summary>
    /// Installs a "system rule" — a coarse protective filter identified by a
    /// key. Returns the created filter IDs (empty if unsupported). Fully
    /// fault-tolerant. Supported keys:
    ///   block_inbound  - block all inbound connections (RECV_ACCEPT v4+v6)
    ///   block_ipv6     - block all IPv6 (connect + accept v6)
    ///   block_forwarding - block routed/transit traffic (IPFORWARD v4+v6)
    ///   block_smb      - block TCP 445 (file sharing) both directions
    ///   block_netbios  - block TCP/UDP 137-139 both directions
    ///   block_rdp_in   - block inbound TCP 3389 (remote desktop)
    ///   block_telnet   - block TCP 23
    /// </summary>
    public List<ulong> AddSystemRule(string key)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(4);
        try
        {
            EnsureReady();
            switch (key)
            {
                case "block_inbound":
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, AppBlockWeight, "Block inbound"));
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, AppBlockWeight, "Block inbound"));
                    break;
                case "block_listen":
                    // Block apps from opening a listening socket — one step earlier
                    // than blocking inbound accept. Optional advanced hardening; each
                    // add is fault-tolerant, so a layer the OS doesn't expose is simply
                    // skipped rather than aborting the rest.
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_LISTEN_V4, AppBlockWeight, "Block listen"));
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_LISTEN_V6, AppBlockWeight, "Block listen"));
                    break;
                case "block_forwarding":
                    // The IPFORWARD layers only exist where routing is possible;
                    // TryAdd keeps a missing layer from aborting the rest.
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_IPFORWARD_V4, AppBlockWeight, "Block forwarding"));
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_IPFORWARD_V6, AppBlockWeight, "Block forwarding"));
                    break;
                case "block_ipv6":
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_CONNECT_V6, AppBlockWeight, "Block IPv6"));
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, AppBlockWeight, "Block IPv6"));
                    break;
                case "stealth":
                    // 1) Block all unsolicited inbound connections.
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, AppBlockWeight, "Stealth: block inbound"));
                    TryAdd(ids, () => AddGlobalBlockFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, AppBlockWeight, "Stealth: block inbound"));
                    // 2) Suppress outbound ICMP "destination unreachable" replies (non-loopback)
                    //    so a port scan gets silence instead of a "closed" signal.
                    uint loopbackFlags = FWP_CONDITION_FLAG_IS_LOOPBACK | FWP_CONDITION_FLAG_IS_APPCONTAINER_LOOPBACK;
                    TryAdd(ids, () => AddIcmpErrorBlock(FWPM_LAYER_OUTBOUND_ICMP_ERROR_V4, loopbackFlags, "Stealth: ICMP v4"));
                    TryAdd(ids, () => AddIcmpErrorBlock(FWPM_LAYER_OUTBOUND_ICMP_ERROR_V6, loopbackFlags, "Stealth: ICMP v6"));
                    break;
                case "block_smb":
                    AddPortBlock(ids, 445, tcp: true, "Block SMB 445");
                    break;
                case "block_netbios":
                    AddPortBlock(ids, 137, tcp: true, "Block NetBIOS 137");
                    AddPortBlock(ids, 138, tcp: false, "Block NetBIOS 138");
                    AddPortBlock(ids, 139, tcp: true, "Block NetBIOS 139");
                    break;
                case "block_rdp_in":
                    // inbound only
                    TryAdd(ids, () => BuildConditionedFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4,
                        AppBlockWeight, FWP_ACTION_BLOCK, "TCP", "", 3389, "Block RDP inbound"));
                    TryAdd(ids, () => BuildConditionedFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6,
                        AppBlockWeight, FWP_ACTION_BLOCK, "TCP", "", 3389, "Block RDP inbound"));
                    break;
                case "block_telnet":
                    AddPortBlock(ids, 23, tcp: true, "Block Telnet 23");
                    break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AddSystemRule({key}) failed: {ex.Message}");
        }
        return ids;
    }

    // What an address and its neighbours need to arrive for the network to work at all: the types
    // Windows Firewall lets in on every network (its "Core Networking" rules): multicast listener
    // 130-132 and 143, router 133-134, neighbour 135-136.
    private static readonly int[] NeighbourMessages = { 130, 131, 132, 133, 134, 135, 136, 143 };

    /// <summary>
    /// A public network (0.99.262): nobody on it connects to this PC, and this PC neither uses
    /// file sharing nor asks around for devices and names there. Every rule carries the adapter;
    /// one without would close every network of this PC. All of them or none.
    /// </summary>
    public List<ulong> AddClosedNetworkRules(ulong adapter)
    {
        if (adapter == 0) throw new ArgumentException("a network rule needs its adapter");
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        EnsureReady();
        const string name = "GunWall public network";
        var ids = new List<ulong>(26);
        void Add(Guid layer, byte weight, uint action, string protocol, int remotePort = 0, int localPort = 0) =>
            ids.Add(BuildConditionedFilter(layer, weight, action, protocol, "", remotePort, name, localPort, adapter));
        try
        {
            // Address assignment (DHCP) and, for ICMPv6, the message type: the kernel keeps it in
            // the local port's field, so without the protocol these would open ports 130 to 143.
            Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, NetworkPermitWeight, FWP_ACTION_PERMIT, "UDP", 67, 68);
            Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, NetworkPermitWeight, FWP_ACTION_PERMIT, "UDP", 547, 546);
            foreach (int type in NeighbourMessages)
                Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, NetworkPermitWeight, FWP_ACTION_PERMIT, "58", localPort: type);

            Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, AppBlockWeight, FWP_ACTION_BLOCK, "Any");
            Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, AppBlockWeight, FWP_ACTION_BLOCK, "Any");
            foreach (var layer in new[] { FWPM_LAYER_ALE_AUTH_CONNECT_V4, FWPM_LAYER_ALE_AUTH_CONNECT_V6 })
            {
                foreach (int port in new[] { 445, 139 }) Add(layer, AppBlockWeight, FWP_ACTION_BLOCK, "TCP", port);
                // NetBIOS names and datagrams, SSDP, WS-Discovery, mDNS, LLMNR.
                foreach (int port in new[] { 137, 138, 1900, 3702, 5353, 5355 }) Add(layer, AppBlockWeight, FWP_ACTION_BLOCK, "UDP", port);
            }
            return ids;
        }
        catch
        {
            foreach (ulong id in ids) TryDeleteFilter(id);
            throw;
        }
    }

    // Block a remote port in both directions (outbound connect + inbound accept),
    // and in both address families. Until 0.99.80 this was v4 only, so "Block
    // NetBIOS", "Block Telnet" and "Block file sharing (SMB)" all left the IPv6
    // path open while reporting themselves applied.
    private void AddPortBlock(List<ulong> ids, int port, bool tcp, string name)
    {
        string proto = tcp ? "TCP" : "UDP";
        foreach (var layer in new[]
        {
            FWPM_LAYER_ALE_AUTH_CONNECT_V4, FWPM_LAYER_ALE_AUTH_CONNECT_V6,
            FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6,
        })
            TryAdd(ids, () => BuildConditionedFilter(layer,
                AppBlockWeight, FWP_ACTION_BLOCK, proto, "", port, name));
    }

    /// <summary>
    /// Generic catalog-driven rule used by the curated system-rule library.
    /// Applies a permit or block on the given protocol/ports in the requested
    /// direction ("out" = connect, "in" = recv-accept, "both" = both). When
    /// <paramref name="ports"/> is empty a single protocol-only filter is made.
    /// Fully fault-tolerant; returns the filter IDs actually created.
    /// </summary>
    public List<ulong> AddServiceRule(bool block, string direction, string protocol, int[] ports, string name)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(4);
        try
        {
            EnsureReady();
            byte weight = block ? AppBlockWeight : AppPermitWeight;
            uint action = block ? FWP_ACTION_BLOCK : FWP_ACTION_PERMIT;

            var layers = new List<Guid>(4);
            // BOTH families, as every other rule path here already does - per-app
            // filters, the special presets, and custom rules all add v4 and v6.
            // This function did not, so until 0.99.80 every port/protocol preset
            // was IPv4-only. "Block file sharing (SMB, port 445)" left SMB over
            // IPv6 open, and said nothing about it. A block that covers half the
            // stack is worse than no block, because it is believed.
            if (direction is "out" or "both")
            {
                layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V4);
                layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V6);
            }
            if (direction is "in" or "both")
            {
                layers.Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4);
                layers.Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6);
            }
            if (layers.Count == 0)
            {
                layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V4);
                layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V6);
            }

            int[] portList = (ports == null || ports.Length == 0) ? new[] { 0 } : ports;
            foreach (int port in portList)
                foreach (var layer in layers)
                    TryAdd(ids, () => BuildConditionedFilter(layer, weight, action, protocol, "", port, name));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AddServiceRule({name}) failed: {ex.Message}");
        }
        return ids;
    }

    /// <summary>Removes a set of previously created filters by ID.</summary>
    /// <summary>
    /// Deletes one filter and RETURNS the result instead of throwing.
    ///
    /// RemoveFilters throws on the first real failure, so a sweep of several
    /// orphans reports one exception and nothing about the rest. During the
    /// 2026-09-12 incident the reset logged "4 orphaned filter(s) found -
    /// removing" and then "sublayer still in use", with no record of what any
    /// individual delete actually returned. That is the one fact needed and the
    /// only one not captured.
    /// </summary>
    /// <summary>
    /// Where subLayerKey sits in a returned FWPM_FILTER0, read from the same struct
    /// definition every filter add relies on rather than written as a number. 80 on
    /// x64, matching the documented layout.
    /// </summary>
    private static readonly int FilterSubLayerOffset =
        (int)Marshal.OffsetOf<FWPM_FILTER0>(nameof(FWPM_FILTER0.subLayerKey));

    /// <summary>
    /// True when a lookup succeeded but the filter is not in GunWall's sublayer.
    ///
    /// Filter ids are numbers the kernel hands out afresh each boot, and GunWall's
    /// filters do not survive one. So after a restart every saved id names either
    /// nothing or a filter some other program - Windows' own firewall, another
    /// security product - was given that number this time. Every add places its
    /// filter in GunWall's sublayer, so the sublayer is the proof of ownership.
    /// </summary>
    private static bool IsForeign(uint lookup, IntPtr filter) =>
        lookup == ERROR_SUCCESS && filter != IntPtr.Zero
        && Marshal.PtrToStructure<Guid>(filter + FilterSubLayerOffset) != SublayerKey;

    /// <summary>
    /// Deletes filter <paramref name="id"/>, only if it is GunWall's (trap 2.44).
    ///
    /// Every caller deletes by a saved id, and at every startup the self-permit's
    /// previous-boot ids are deleted before anything else - numbers that, if Windows
    /// made more boot-time filters this time, belong to someone else. A successful
    /// delete was silent, so nothing would ever have shown it. A foreign filter is
    /// left alone and reported as not found: as far as GunWall is concerned, its own
    /// filter by that number is already gone.
    /// </summary>
    public uint TryDeleteFilter(ulong id)
    {
        EnsureReady();
        IntPtr p = IntPtr.Zero;
        try
        {
            uint g = FwpmFilterGetById0(_engine, id, out p);
            if (IsForeign(g, p))
            {
                DiagnosticLog.Log($"WFP: filter {id} left alone - that number now names another "
                                + "program's filter (ids are reissued each boot), so GunWall's own is already gone.");
                return FWP_E_FILTER_NOT_FOUND;
            }
        }
        finally { if (p != IntPtr.Zero) { try { FwpmFreeMemory0(ref p); } catch { } } }
        return FwpmFilterDeleteById0(_engine, id);
    }

    /// <summary>Deletes GunWall's sublayer, returning the result rather than
    /// throwing. FWP_E_IN_USE means filters still reference it.</summary>
    public uint TryDeleteSublayer()
    {
        EnsureReady();
        var key = SublayerKey;
        return FwpmSubLayerDeleteByKey0(_engine, ref key);
    }

    public void RemoveFilters(IEnumerable<ulong> filterIds)
    {
        EnsureReady();
        foreach (var id in filterIds)
        {
            // Ignore "not found" so removal is idempotent across restarts. Through
            // TryDeleteFilter, which deletes only GunWall's own (trap 2.44).
            uint r = TryDeleteFilter(id);
            const uint FWP_E_FILTER_NOT_FOUND = 0x80320003;
            if (r != ERROR_SUCCESS && r != FWP_E_FILTER_NOT_FOUND)
                throw new WfpException(nameof(FwpmFilterDeleteById0), r);
        }
    }

    /// <summary>Every filter in GunWall's sublayer, including ones it has lost the
    /// id for, read from the filter engine itself.
    ///
    /// Orphans are why this exists: a crash between installing a filter and saving
    /// its id, or a store cleared before its filters were deleted, leaves a filter
    /// GunWall can no longer name, and deleting the sublayer then returns
    /// FWP_E_IN_USE.
    ///
    /// Until 0.99.169 this ran `netsh wfp show filters` and parsed its XML: a second
    /// process, hundreds of milliseconds to seconds, and once 4 of 144 live filters.
    /// The native listing reads a FWPM_FILTER0 layout checked field by field against
    /// the Windows headers (WfpNative.cs). 0.99.169 and 0.99.170 ran both and
    /// compared them on hardware: the same ids every time (trap 2.50 explains the
    /// one apparent difference). netsh was removed in 0.99.171.
    ///
    /// Throws when the listing fails. Every caller already treats an exception as
    /// "could not enumerate"; returning an empty list instead would read as "the
    /// sublayer is empty" (trap 2.20).</summary>
    public List<ulong> FindAllSublayerFilterIds()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        List<ulong>? native;
        string? why;
        try { native = EnumerateSublayerNative(out why); }
        catch (Exception ex) { native = null; why = $"{ex.GetType().Name}: {ex.Message}"; }

        if (native != null)
        {
            RecordEnumeration(native.Count, sw.ElapsedMilliseconds);
            return native;
        }

        bool first;
        lock (_enumLock) { _enumFailureCount++; first = _enumFailures.Add(why ?? "unknown"); }
        if (first)
            DiagnosticLog.Log($"Filter enumeration failed ({why}). Repeats of this reason are counted, not logged.");
        throw new InvalidOperationException($"Listing GunWall's filters failed: {why}");
    }

    /// <summary>Entries per FwpmFilterEnum0 call. Any value works; this keeps each
    /// returned block small while listing a few thousand filters in a few calls.</summary>
    private const uint EnumPageSize = 256;

    /// <summary>A bound on pages, so an engine that never reports the end cannot
    /// hold this loop forever. 4,096 pages is a million filters.</summary>
    private const int EnumMaxPages = 4096;

    /// <summary>Where filterId sits in a returned FWPM_FILTER0 - 176 on x64 - taken
    /// from the struct, like <see cref="FilterSubLayerOffset"/>, never written as a
    /// number.</summary>
    private static readonly int FilterIdOffset =
        (int)Marshal.OffsetOf<FWPM_FILTER0>(nameof(FWPM_FILTER0.filterId));

    /// <summary>
    /// Lists every filter in the engine and returns the ids of those in GunWall's
    /// sublayer. Null, with the reason, when the engine is not open or any call
    /// fails - a failed listing is not an empty sublayer (trap 2.20).
    ///
    /// Only two fields are read from each entry: subLayerKey, compared first, and
    /// filterId, read only from GunWall's own. Each page is freed before the next
    /// is requested, and the enum handle is destroyed on every path.
    /// </summary>
    private List<ulong>? EnumerateSublayerNative(out string? failure)
    {
        failure = null;
        EnsureReady();
        if (_engine == IntPtr.Zero) { failure = "engine not open"; return null; }

        uint r = FwpmFilterCreateEnumHandle0(_engine, IntPtr.Zero, out IntPtr handle);
        if (r != ERROR_SUCCESS || handle == IntPtr.Zero)
        {
            failure = $"FwpmFilterCreateEnumHandle0 returned 0x{r:X8}";
            return null;
        }

        var found = new List<ulong>();
        try
        {
            for (int page = 0; ; page++)
            {
                if (page >= EnumMaxPages) { failure = "no end of listing after 4,096 pages"; return null; }

                IntPtr entries = IntPtr.Zero;
                uint n = 0;
                try
                {
                    r = FwpmFilterEnum0(_engine, handle, EnumPageSize, out entries, out n);
                    if (r != ERROR_SUCCESS) { failure = $"FwpmFilterEnum0 returned 0x{r:X8}"; return null; }
                    if (n > EnumPageSize) { failure = $"FwpmFilterEnum0 returned {n} entries for {EnumPageSize} requested"; return null; }
                    if (n > 0 && entries == IntPtr.Zero) { failure = "FwpmFilterEnum0 returned entries without an array"; return null; }

                    for (int i = 0; i < (int)n; i++)
                    {
                        IntPtr filter = Marshal.ReadIntPtr(entries, i * IntPtr.Size);
                        if (filter == IntPtr.Zero) continue;
                        if (Marshal.PtrToStructure<Guid>(filter + FilterSubLayerOffset) != SublayerKey) continue;
                        ulong id = (ulong)Marshal.ReadInt64(filter + FilterIdOffset);
                        if (id != 0) found.Add(id);
                    }
                }
                finally
                {
                    if (entries != IntPtr.Zero) FwpmFreeMemory0(ref entries);
                }
                if (n < EnumPageSize) break;
            }
        }
        finally
        {
            FwpmFilterDestroyEnumHandle0(_engine, handle);
        }
        return found;
    }

    // ---- enumeration diagnostics (diagnostics export)
    private static readonly object _enumLock = new();
    private static readonly HashSet<string> _enumFailures = new();
    private static int _enumFailureCount;
    private static int _enumLastCount = -1;
    private static long _enumLastMs;

    private static void RecordEnumeration(int count, long ms)
    {
        lock (_enumLock) { _enumLastCount = count; _enumLastMs = ms; }
    }

    /// <summary>One line for the diagnostics export.</summary>
    public static string EnumerationSummary()
    {
        lock (_enumLock)
            return (_enumLastCount < 0
                       ? "Filter enumeration: not run yet"
                       : $"Filter enumeration: native, filters={_enumLastCount}, {_enumLastMs} ms")
                 + $", failures={_enumFailureCount}"
                 + (_enumFailures.Count > 0 ? $", reasons=[{string.Join(" | ", _enumFailures)}]" : "");
    }

    /// Tears down GunWall's sublayer. **Filters must already be gone.**
    ///
    /// WFP does not cascade: FwpmSubLayerDeleteByKey0 returns FWP_E_IN_USE
    /// (0x8032000A, "the object is referenced by other objects so cannot be
    /// deleted") while a single filter still references the sublayer. The old
    /// comment here claimed this removed "every filter inside it", which is what
    /// the engine will not do, and the mismatch threw a raw WFP error at the user
    /// from the Reset firewall button.
    ///
    /// Returns true if the sublayer went away. False means filters remain - not
    /// an exception, because by the time this is called the caller has already
    /// deleted everything it knows about, and anything left is an orphan from a
    /// crash or an older install. Throwing there would abort the reset and leave
    /// the saved rules in place too, which is how a "run this before
    /// uninstalling" button left a machine filtering with nothing to manage it.
    /// </summary>
    public bool RemoveAllFiltering()
    {
        EnsureReady();
        var key = SublayerKey;
        uint r = FwpmSubLayerDeleteByKey0(_engine, ref key);
        const uint FWP_E_SUBLAYER_NOT_FOUND = 0x80320007;
        const uint FWP_E_IN_USE = 0x8032000A;

        if (r == FWP_E_IN_USE)
        {
            Services.DiagnosticLog.Log(
                "Reset: sublayer still referenced by filters this build does not have "
                + "ids for (orphans from a crash or an earlier install). Everything "
                + "tracked has been removed; the sublayer was left in place.");
            EnsureSublayer();
            return false;
        }

        if (r != ERROR_SUCCESS && r != FWP_E_SUBLAYER_NOT_FOUND)
            throw new WfpException(nameof(FwpmSubLayerDeleteByKey0), r);
        // Recreate an empty sublayer so the engine stays usable.
        EnsureSublayer();
        return true;
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerable<Guid> AllAppLayers()
    {
        // ALE layers: TCP connect/accept. These are the layers the poll-based
        // detector can actually observe, so detection and blocking stay in sync.
        // (Transport/ICMP layers are defined in WfpNative for the event-engine
        // path, but are intentionally NOT filtered here: adding a block-all on
        // them makes blocked traffic invisible to polling, which silently kills
        // the approval popups. They will be re-enabled together with the event
        // engine, which can see transport-layer events.)
        yield return FWPM_LAYER_ALE_AUTH_CONNECT_V4;
        yield return FWPM_LAYER_ALE_AUTH_CONNECT_V6;
        yield return FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4;
        yield return FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6;
    }

    /// <summary>
    /// Produces a WFP "app ID" blob for an executable. The blob is the file's
    /// NT device path as a lowercase, null-terminated wide string.
    ///
    /// Normally we let the OS build it (FwpmGetAppIdFromFileName0). But that API
    /// opens the file to canonicalize it, which self-protected processes such as
    /// antivirus (e.g. avp.exe) deny with ERROR_ACCESS_DENIED (5). In that case
    /// we build the blob ourselves from the path string — no file handle needed.
    ///
    /// The returned pointer is always owned by us (AllocHGlobal); callers free it
    /// with Marshal.FreeHGlobal, NOT FwpmFreeMemory0.
    /// </summary>
    private IntPtr GetAppId(string exePath, out FWP_BYTE_BLOB blob)
    {
        uint r = FwpmGetAppIdFromFileName0(exePath, out IntPtr apiPtr);
        if (r == ERROR_SUCCESS)
        {
            try
            {
                // Copy the OS-provided blob into memory we own, then free theirs.
                var apiBlob = Marshal.PtrToStructure<FWP_BYTE_BLOB>(apiPtr);
                byte[] data = new byte[apiBlob.size];
                Marshal.Copy(apiBlob.data, data, 0, (int)apiBlob.size);
                return AllocBlob(data, out blob);
            }
            finally { FwpmFreeMemory0(ref apiPtr); }
        }

        const uint ERROR_ACCESS_DENIED = 5;
        if (r == ERROR_ACCESS_DENIED)
        {
            // Self-protected process: build the app ID manually from the path.
            string ntPath = DosToNtPath(exePath);
            byte[] data = System.Text.Encoding.Unicode.GetBytes(ntPath + '\0');
            return AllocBlob(data, out blob);
        }

        throw new WfpException(nameof(FwpmGetAppIdFromFileName0), r);
    }

    /// <summary>Allocates an FWP_BYTE_BLOB in unmanaged memory holding the bytes.</summary>
    private static IntPtr AllocBlob(byte[] data, out FWP_BYTE_BLOB blob)
    {
        IntPtr dataPtr = Marshal.AllocHGlobal(data.Length);
        Marshal.Copy(data, 0, dataPtr, data.Length);
        blob = new FWP_BYTE_BLOB { size = (uint)data.Length, data = dataPtr };

        // Store the blob struct itself in unmanaged memory and return that ptr,
        // so the caller's free releases everything (struct ptr + data ptr).
        IntPtr blobPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_BYTE_BLOB>());
        Marshal.StructureToPtr(blob, blobPtr, false);
        return blobPtr;
    }

    /// <summary>
    /// Converts a DOS path (C:\dir\file.exe) to its NT device path
    /// (\device\harddiskvolumeN\dir\file.exe), lowercased, without opening the
    /// file. Falls back to the original path if the drive can't be mapped.
    /// </summary>
    private static string DosToNtPath(string dosPath)
    {
        try
        {
            if (dosPath.Length >= 2 && dosPath[1] == ':')
            {
                string drive = dosPath[..2]; // "C:"
                var sb = new System.Text.StringBuilder(1024);
                uint n = QueryDosDeviceW(drive, sb, (uint)sb.Capacity);
                if (n != 0)
                {
                    string device = sb.ToString();          // \Device\HarddiskVolume3
                    string rest = dosPath[2..];             // \dir\file.exe
                    return (device + rest).ToLowerInvariant();
                }
            }
        }
        catch { /* fall through */ }
        return dosPath.ToLowerInvariant();
    }

    private void FreeAppId(IntPtr blobPtr)
    {
        if (blobPtr == IntPtr.Zero) return;
        try
        {
            var blob = Marshal.PtrToStructure<FWP_BYTE_BLOB>(blobPtr);
            if (blob.data != IntPtr.Zero) Marshal.FreeHGlobal(blob.data);
        }
        catch { /* best effort */ }
        Marshal.FreeHGlobal(blobPtr);
    }

    private ulong AddLoopbackPermitFilter(Guid layer)
    {
        IntPtr condPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWPM_FILTER_CONDITION0>());
        try
        {
            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_FLAGS,
                matchType = FWP_MATCH_FLAGS_ALL_SET,
                conditionValue = new FWP_CONDITION_VALUE0
                {
                    type = FWP_UINT32,
                    value = FWP_CONDITION_FLAG_IS_LOOPBACK
                }
            };
            Marshal.StructureToPtr(cond, condPtr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = InfraPermitWeight },
                numFilterConditions = 1,
                filterCondition = condPtr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                displayData = new FWPM_DISPLAY_DATA0
                {
                    name = "GunWall Loopback Permit",
                    description = "Keeps localhost traffic working in strict mode"
                }
            };

            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condPtr);
        }
    }

    /// <summary>
    /// Stealth helper: blocks outbound ICMP "destination unreachable" (type 3)
    /// for non-loopback traffic, so closed ports don't announce themselves to a
    /// scanner. Two conditions: FLAGS none-of(loopback) + ICMP_TYPE == 3.
    /// </summary>
    private ulong AddIcmpErrorBlock(Guid layer, uint loopbackFlags, string name)
    {
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr conds = Marshal.AllocHGlobal(condSize * 2);
        try
        {
            var c0 = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_FLAGS,
                matchType = FWP_MATCH_FLAGS_NONE_SET,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT32, value = loopbackFlags }
            };
            var c1 = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_ICMP_TYPE,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT16, value = 3 } // destination unreachable
            };
            Marshal.StructureToPtr(c0, conds, false);
            Marshal.StructureToPtr(c1, conds + condSize, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 2,
                filterCondition = conds,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = "GunWall Stealth", description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally { Marshal.FreeHGlobal(conds); }
    }

    /// <summary>Permits an outbound/inbound IPv4 CIDR range at highest importance.</summary>
    private ulong AddV4RangePermitFilter(Guid layer, string baseAddress, byte prefix)
    {
        var maskStruct = new FWP_V4_ADDR_AND_MASK
        {
            addr = IpToHost(baseAddress),
            mask = prefix == 0 ? 0 : 0xFFFFFFFF << (32 - prefix)
        };
        IntPtr maskPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_V4_ADDR_AND_MASK>());
        IntPtr condPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWPM_FILTER_CONDITION0>());
        try
        {
            Marshal.StructureToPtr(maskStruct, maskPtr, false);
            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0
                {
                    type = FWP_V4_ADDR_MASK,
                    value = (ulong)maskPtr.ToInt64()
                }
            };
            Marshal.StructureToPtr(cond, condPtr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = InfraPermitWeight },
                numFilterConditions = 1,
                filterCondition = condPtr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                displayData = new FWPM_DISPLAY_DATA0
                {
                    name = "GunWall Infrastructure",
                    description = $"Permit {baseAddress}/{prefix}"
                }
            };

            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condPtr);
            Marshal.FreeHGlobal(maskPtr);
        }
    }

    /// <summary>Permits a remote port (e.g. DNS 53) at highest importance.</summary>
    private ulong AddRemotePortPermitFilter(Guid layer, ushort port)
    {
        IntPtr condPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWPM_FILTER_CONDITION0>());
        try
        {
            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_PORT,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0
                {
                    type = FWP_UINT16,
                    value = port
                }
            };
            Marshal.StructureToPtr(cond, condPtr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = InfraPermitWeight },
                numFilterConditions = 1,
                filterCondition = condPtr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_PERMIT },
                displayData = new FWPM_DISPLAY_DATA0
                {
                    name = "GunWall DNS Permit",
                    description = $"Permit remote port {port}"
                }
            };

            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condPtr);
        }
    }

    /// <summary>Converts a dotted IPv4 string to a host-order uint for WFP.</summary>
    private static uint IpToHost(string ip)
    {
        var parts = ip.Split('.');
        return ((uint)byte.Parse(parts[0]) << 24) |
               ((uint)byte.Parse(parts[1]) << 16) |
               ((uint)byte.Parse(parts[2]) << 8) |
               byte.Parse(parts[3]);
    }

    /// <summary>
    /// Installs a custom rule (block/allow by remote address / port / protocol /
    /// direction) as a WFP filter with multiple conditions. Returns the created
    /// filter IDs. Fully fault-tolerant: any marshalling or layer issue is caught
    /// and results in zero filters rather than an exception, so an unsupported
    /// condition can never crash the app — the rule is simply marked "not
    /// applied" by the caller when the returned list is empty.
    /// </summary>
    public List<ulong> AddCustomRule(
        bool block, bool outbound, string protocol, string remoteAddress, int remotePort, int localPort = 0)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(2);
        try
        {
            EnsureReady();

            // Choose layers: outbound vs inbound, v4 (and v6 if no v4 address).
            var layers = new List<Guid>();
            if (outbound)
            {
                layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V4);
                if (string.IsNullOrEmpty(remoteAddress)) layers.Add(FWPM_LAYER_ALE_AUTH_CONNECT_V6);
            }
            else
            {
                layers.Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4);
                if (string.IsNullOrEmpty(remoteAddress)) layers.Add(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6);
            }

            byte weight = block ? AppBlockWeight : AppPermitWeight;
            uint action = block ? FWP_ACTION_BLOCK : FWP_ACTION_PERMIT;

            foreach (var layer in layers)
            {
                try { ids.Add(BuildConditionedFilter(layer, weight, action,
                    protocol, remoteAddress, remotePort, "GunWall Custom Rule", localPort)); }
                catch (WfpException ex)
                {
                    System.Diagnostics.Debug.WriteLine($"custom rule layer skipped: 0x{ex.Code:X8}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AddCustomRule failed: {ex.Message}");
        }
        return ids;
    }

    private ulong BuildConditionedFilter(
        Guid layer, byte weight, uint action,
        string protocol, string remoteAddress, int remotePort, string name, int localPort = 0, ulong adapter = 0)
    {
        // Assemble the conditions we actually need.
        var conds = new List<FWPM_FILTER_CONDITION0>(3);
        var holds = new List<IntPtr>(); // unmanaged buffers to free afterward

        try
        {
            // Protocol condition (UINT8).
            //
            // "TCP" and "UDP" are the names the rule UI offers. A bare number is
            // also accepted, for the transition protocols that have no port and
            // therefore no other way to be named - 6to4 and ISATAP are IP
            // protocol 41, carried directly over IPv4 with no TCP or UDP header.
            //
            // The old mapping fell through to null for anything it did not
            // recognise, and a null protocol means NO PROTOCOL CONDITION - the
            // filter then matches every protocol on the given ports. So a preset
            // asking for "41" would not have failed; it would have quietly become
            // a permit for everything. Widening a rule is a worse outcome than
            // refusing it, so unrecognised values are now rejected by the
            // preset-protocol release check rather than being dropped
            // here on the way to the kernel.
            byte? proto = protocol?.ToUpperInvariant() switch
            {
                "TCP" => (byte)6,
                "UDP" => (byte)17,
                var s when byte.TryParse(s, out var n) && n > 0 => n,
                _ => (byte?)null
            };
            if (proto.HasValue)
            {
                conds.Add(new FWPM_FILTER_CONDITION0
                {
                    fieldKey = FWPM_CONDITION_IP_PROTOCOL,
                    matchType = FWP_MATCH_EQUAL,
                    conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT8, value = proto.Value }
                });
            }

            // Remote port condition (UINT16).
            if (remotePort > 0)
            {
                conds.Add(new FWPM_FILTER_CONDITION0
                {
                    fieldKey = FWPM_CONDITION_IP_REMOTE_PORT,
                    matchType = FWP_MATCH_EQUAL,
                    conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT16, value = (ushort)remotePort }
                });
            }

            // Local port condition (UINT16) — matches the port on THIS machine.
            if (localPort > 0)
            {
                conds.Add(new FWPM_FILTER_CONDITION0
                {
                    fieldKey = FWPM_CONDITION_IP_LOCAL_PORT,
                    matchType = FWP_MATCH_EQUAL,
                    conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT16, value = (ushort)localPort }
                });
            }

            // Adapter condition: the value is a pointer to the 64-bit LUID.
            if (adapter != 0)
            {
                IntPtr luid = Marshal.AllocHGlobal(sizeof(ulong));
                Marshal.WriteInt64(luid, unchecked((long)adapter));
                holds.Add(luid);
                conds.Add(new FWPM_FILTER_CONDITION0
                {
                    fieldKey = FWPM_CONDITION_IP_LOCAL_INTERFACE,
                    matchType = FWP_MATCH_EQUAL,
                    conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_UINT64, value = (ulong)luid.ToInt64() }
                });
            }

            // Remote address condition. Accepts a single IPv4 (treated as /32)
            // or CIDR notation like 192.168.1.0/24 to match a whole subnet.
            if (!string.IsNullOrEmpty(remoteAddress))
            {
                string addrPart = remoteAddress;
                uint maskBits = 0xFFFFFFFF; // /32 default
                int slash = remoteAddress.IndexOf('/');
                if (slash >= 0)
                {
                    addrPart = remoteAddress[..slash];
                    if (int.TryParse(remoteAddress[(slash + 1)..], out int prefix) &&
                        prefix is >= 0 and <= 32)
                    {
                        maskBits = prefix == 0 ? 0u : 0xFFFFFFFF << (32 - prefix);
                    }
                }

                var mask = new FWP_V4_ADDR_AND_MASK { addr = IpToHost(addrPart), mask = maskBits };
                IntPtr maskPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_V4_ADDR_AND_MASK>());
                Marshal.StructureToPtr(mask, maskPtr, false);
                holds.Add(maskPtr);
                conds.Add(new FWPM_FILTER_CONDITION0
                {
                    fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                    matchType = FWP_MATCH_EQUAL,
                    conditionValue = new FWP_CONDITION_VALUE0
                    { type = FWP_V4_ADDR_MASK, value = (ulong)maskPtr.ToInt64() }
                });
            }

            // Marshal the condition array contiguously.
            int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
            IntPtr condArray = Marshal.AllocHGlobal(condSize * Math.Max(conds.Count, 1));
            holds.Add(condArray);
            for (int i = 0; i < conds.Count; i++)
                Marshal.StructureToPtr(conds[i], condArray + i * condSize, false);

            uint flags = FilterFlags;
            if (action == FWP_ACTION_BLOCK) flags |= FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT;

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = flags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = weight },
                numFilterConditions = (uint)conds.Count,
                filterCondition = conds.Count > 0 ? condArray : IntPtr.Zero,
                action = new FWPM_ACTION0 { type = action },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };

            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            foreach (var h in holds) Marshal.FreeHGlobal(h);
        }
    }

    private ulong AddAppFilter(Guid layer, FWP_BYTE_BLOB appIdBlob, byte weight, uint action, string name)
    {
        // Marshal one FWPM_FILTER_CONDITION0 (APP_ID == app) into native memory.
        // The condition's byteBlob value must point to an FWP_BYTE_BLOB; we copy
        // the blob into unmanaged memory so its lifetime spans the Add call.
        IntPtr blobPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_BYTE_BLOB>());
        IntPtr condPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWPM_FILTER_CONDITION0>());
        try
        {
            Marshal.StructureToPtr(appIdBlob, blobPtr, false);

            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_ALE_APP_ID,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0
                {
                    type = FWP_BYTE_BLOB_TYPE,
                    value = (ulong)blobPtr.ToInt64()
                }
            };
            Marshal.StructureToPtr(cond, condPtr, false);

            // Block actions must clear the action right so they can't be
            // overridden by lower-priority permits elsewhere in the system.
            uint flags = FilterFlags;
            if (action == FWP_ACTION_BLOCK) flags |= FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT;

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = flags,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = weight },
                numFilterConditions = 1,
                filterCondition = condPtr,
                action = new FWPM_ACTION0 { type = action },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };

            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condPtr);
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    // ---- Network scopes (per-app) -----------------------------------------
    // Well-known IPv6 ranges used by the scope blocks.
    private static readonly byte[] V6Loopback  = new byte[16] { 0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,1 }; // ::1
    private static readonly byte[] V6Ula       = new byte[16] { 0xFC,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,0 }; // fc00::/7
    private static readonly byte[] V6LinkLocal = new byte[16] { 0xFE,0x80,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,0 }; // fe80::/10
    private static readonly byte[] V6Global    = new byte[16] { 0x20,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,0 }; // 2000::/3 (all routable IPv6)

    /// <summary>
    /// Installs a per-app "network scope" block. scope is "local" (loopback),
    /// "lan" (private/link-local ranges) or "incoming" (inbound to this app).
    /// Each filter is added through the fault-tolerant TryAdd path, so a range or
    /// layer the OS rejects is skipped rather than aborting the rest. Returns the
    /// installed filter ids (empty if none took).
    /// </summary>
    /// <summary>The public IPv4 space as mask CIDRs - the exact complement of
    /// the local/LAN/reserved blocks (0/8, 10/8, 127/8, 169.254/16, 172.16/12,
    /// 192.168/16, 224/3), programmatically derived and coverage-verified.
    /// 46 entries; each becomes one 2-condition block filter for the app.</summary>
    private static readonly (string Base, byte Prefix)[] PublicV4Cidrs =
    {
        ("1.0.0.0", 8), ("2.0.0.0", 7), ("4.0.0.0", 6), ("8.0.0.0", 7),
        ("11.0.0.0", 8), ("12.0.0.0", 6), ("16.0.0.0", 4), ("32.0.0.0", 3),
        ("64.0.0.0", 3), ("96.0.0.0", 4), ("112.0.0.0", 5), ("120.0.0.0", 6),
        ("124.0.0.0", 7), ("126.0.0.0", 8), ("128.0.0.0", 3), ("160.0.0.0", 5),
        ("168.0.0.0", 8), ("169.0.0.0", 9), ("169.128.0.0", 10), ("169.192.0.0", 11),
        ("169.224.0.0", 12), ("169.240.0.0", 13), ("169.248.0.0", 14), ("169.252.0.0", 15),
        ("169.255.0.0", 16), ("170.0.0.0", 7), ("172.0.0.0", 12), ("172.32.0.0", 11),
        ("172.64.0.0", 10), ("172.128.0.0", 9), ("173.0.0.0", 8), ("174.0.0.0", 7),
        ("176.0.0.0", 4), ("192.0.0.0", 9), ("192.128.0.0", 11), ("192.160.0.0", 13),
        ("192.169.0.0", 16), ("192.170.0.0", 15), ("192.172.0.0", 14), ("192.176.0.0", 12),
        ("192.192.0.0", 10), ("193.0.0.0", 8), ("194.0.0.0", 7), ("196.0.0.0", 6),
        ("200.0.0.0", 5), ("208.0.0.0", 4),
    };

    public List<ulong> AddAppScopeBlock(string exePath, string scope)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(8);
        EnsureReady();
        IntPtr appIdPtr = GetAppId(exePath, out FWP_BYTE_BLOB blob);
        try
        {
            switch (scope)
            {
                case "incoming":
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block incoming"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block incoming"));
                    break;
                case "server":
                    // Deny this app the server role outright. RESOURCE_ASSIGNMENT
                    // stops bind() (TCP and UDP); AUTH_LISTEN stops listen() for
                    // TCP; RECV_ACCEPT is the belt-and-braces backstop. Each add
                    // is fault-tolerant, so a layer this Windows build doesn't
                    // expose is skipped rather than aborting the rest.
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V4, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V6, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_LISTEN_V4, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_LISTEN_V6, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    TryAdd(ids, () => AddAppFilter(FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6, blob, AppBlockWeight, FWP_ACTION_BLOCK, "Scope: block server"));
                    break;
                case "local":
                    TryAdd(ids, () => AddAppRangeBlockFilterV4(FWPM_LAYER_ALE_AUTH_CONNECT_V4, blob, "127.0.0.0", 8, "Scope: block device-local"));
                    TryAdd(ids, () => AddAppRangeBlockFilterV6(FWPM_LAYER_ALE_AUTH_CONNECT_V6, blob, V6Loopback, 128, "Scope: block device-local"));
                    break;
                case "lan":
                    foreach (var range in new[] { ("10.0.0.0", (byte)8), ("172.16.0.0", (byte)12),
                                                  ("192.168.0.0", (byte)16), ("169.254.0.0", (byte)16) })
                    {
                        var baseAddr = range.Item1; var prefix = range.Item2;
                        TryAdd(ids, () => AddAppRangeBlockFilterV4(FWPM_LAYER_ALE_AUTH_CONNECT_V4, blob, baseAddr, prefix, "Scope: block LAN"));
                    }
                    TryAdd(ids, () => AddAppRangeBlockFilterV6(FWPM_LAYER_ALE_AUTH_CONNECT_V6, blob, V6Ula, 7, "Scope: block LAN"));
                    TryAdd(ids, () => AddAppRangeBlockFilterV6(FWPM_LAYER_ALE_AUTH_CONNECT_V6, blob, V6LinkLocal, 10, "Scope: block LAN"));
                    break;
                case "internet":
                    foreach (var (baseAddr, prefix) in PublicV4Cidrs)
                        TryAdd(ids, () => AddAppRangeBlockFilterV4(FWPM_LAYER_ALE_AUTH_CONNECT_V4, blob, baseAddr, prefix, "Scope: block Internet"));
                    // All globally-routable IPv6 lives in 2000::/3 - one filter covers it.
                    TryAdd(ids, () => AddAppRangeBlockFilterV6(FWPM_LAYER_ALE_AUTH_CONNECT_V6, blob, V6Global, 3, "Scope: block Internet"));
                    break;
            }
        }
        finally { FreeAppId(appIdPtr); }
        return ids;
    }

    /// <summary>§1: reactively block one remote IPv4 for one app (app-ID + that /32).
    /// Reuses the proven 2-condition scope-block filter path. IPv4 only (the GeoIP
    /// table is IPv4); a non-IPv4 / unparseable address is a no-op.</summary>
    /// <summary>
    /// Blocks every application from reaching one IPv4 address.
    ///
    /// This is how a domain blocklist is enforced now that GunWall does not
    /// answer the machine's DNS: the passive observer reports which addresses a
    /// blocked name resolved to, and those addresses are blocked here. The
    /// enforcement therefore happens in the kernel, where it cannot be evaded
    /// by an application choosing its own resolver.
    /// </summary>
    /// <summary>
    /// Blocks one named Windows service, even when it shares a process with
    /// others.
    ///
    /// A rule written against svchost.exe applies to every service inside it,
    /// which is why blocking telemetry that way also stops Windows Update. The
    /// ALE_USER_ID condition compares the connecting token against a security
    /// descriptor naming just this service's SID, so only that service matches.
    /// Both address families and both directions are covered.
    /// </summary>
    public List<ulong> AddServiceBlock(string serviceName)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(4);
        EnsureReady();

        string sddl = GunWall.Services.ServiceSidService.SddlForServiceName(serviceName);
        if (sddl.Length == 0) return ids;

        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, SDDL_REVISION_1,
                out IntPtr sd, out uint sdSize) || sd == IntPtr.Zero)
        {
            DiagnosticLogSafe($"Service block: could not build a descriptor for '{serviceName}' " +
                              $"(err {Marshal.GetLastWin32Error()}).");
            return ids;
        }

        try
        {
            foreach (var layer in new[]
                     {
                         FWPM_LAYER_ALE_AUTH_CONNECT_V4, FWPM_LAYER_ALE_AUTH_CONNECT_V6,
                         FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4, FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6
                     })
            {
                Guid captured = layer;
                TryAdd(ids, () => AddUserIdBlockFilter(captured, sd, sdSize,
                                                       $"Service block: {serviceName}"));
            }
        }
        finally { LocalFree(sd); }

        if (ids.Count == 0)
            DiagnosticLogSafe($"Service block: no filter was accepted for '{serviceName}'.");
        return ids;
    }

    /// <summary>A block filter conditioned on the connecting account's identity.</summary>
    private ulong AddUserIdBlockFilter(Guid layer, IntPtr sd, uint sdSize, string name)
    {
        var blob = new FWP_BYTE_BLOB { size = sdSize, data = sd };
        int blobSize = Marshal.SizeOf<FWP_BYTE_BLOB>();
        IntPtr blobPtr = Marshal.AllocHGlobal(blobSize);
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condArr = Marshal.AllocHGlobal(condSize);
        try
        {
            Marshal.StructureToPtr(blob, blobPtr, false);
            var cond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_ALE_USER_ID,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0
                { type = FWP_SECURITY_DESCRIPTOR_TYPE, value = (ulong)blobPtr.ToInt64() }
            };
            Marshal.StructureToPtr(cond, condArr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags | FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 1,
                filterCondition = condArr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condArr);
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    /// <summary>Blocks one remote address for every application.
    ///
    /// Handles v4 AND v6. Until 0.99.100 this returned an empty list for any IPv6
    /// address and the caller reported "Blocked domain enforced" anyway - a block
    /// that covered half the stack while saying it covered all of it. A site on a
    /// CDN with AAAA records simply kept loading, and the log said it was blocked.
    ///
    /// That is the same failure as the IPv4-only port rules fixed in 0.99.80, and
    /// it is the worse half of the pair: a rule that does not apply is visible, a
    /// rule that applies to only one address family is not.</summary>
    public List<ulong> AddGlobalRemoteIpBlock(string address, string reason)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(2);
        EnsureReady();
        if (!System.Net.IPAddress.TryParse(address, out var ip)) return ids;

        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            TryAdd(ids, () => AddRangeBlockFilterV4(
                FWPM_LAYER_ALE_AUTH_CONNECT_V4, address, 32, reason));
        }
        else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            byte[] addr16 = ip.GetAddressBytes();
            if (addr16.Length != 16) return ids;
            TryAdd(ids, () => AddRangeBlockFilterV6(
                FWPM_LAYER_ALE_AUTH_CONNECT_V6, addr16, 128, reason));
        }
        return ids;
    }

    /// <summary>A 1-condition block filter: remote IPv6 in base/prefix, all apps.
    ///
    /// Derived from AddAppRangeBlockFilterV6 by removing the app condition, rather
    /// than written fresh: that layout is already proven on hardware, and the only
    /// difference here is one fewer condition. Nothing about the FWP_V6_ADDR_MASK
    /// marshalling is new or recalled.</summary>
    private ulong AddRangeBlockFilterV6(Guid layer, byte[] addr16, byte prefix, string name)
    {
        var v6 = new FWP_V6_ADDR_AND_MASK { addr = addr16, prefixLength = prefix };
        IntPtr v6Ptr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_V6_ADDR_AND_MASK>());
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condArr = Marshal.AllocHGlobal(condSize);
        try
        {
            Marshal.StructureToPtr(v6, v6Ptr, false);
            var rangeCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_V6_ADDR_MASK, value = (ulong)v6Ptr.ToInt64() }
            };
            Marshal.StructureToPtr(rangeCond, condArr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags | FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 1,
                filterCondition = condArr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condArr);
            Marshal.FreeHGlobal(v6Ptr);
        }
    }

    /// <summary>A single-condition block filter: remote IPv4 in base/prefix,
    /// for any application.</summary>
    private ulong AddRangeBlockFilterV4(Guid layer, string baseAddress, byte prefix, string name)
    {
        var maskStruct = new FWP_V4_ADDR_AND_MASK
        {
            addr = IpToHost(baseAddress),
            mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix)
        };
        int maskSize = Marshal.SizeOf<FWP_V4_ADDR_AND_MASK>();
        IntPtr maskPtr = Marshal.AllocHGlobal(maskSize);
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condArr = Marshal.AllocHGlobal(condSize);
        try
        {
            Marshal.StructureToPtr(maskStruct, maskPtr, false);
            var rangeCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_V4_ADDR_MASK, value = (ulong)maskPtr.ToInt64() }
            };
            Marshal.StructureToPtr(rangeCond, condArr, false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags | FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 1,
                filterCondition = condArr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condArr);
            Marshal.FreeHGlobal(maskPtr);
        }
    }

    /// <summary>Blocks one application from reaching one address. Both families.
    ///
    /// This is the narrow form of a domain block, and the one that should be
    /// preferred whenever the application is known. A global address block is
    /// correct only when the address belongs to the blocked site alone; scoped to
    /// the process that asked for the name, the same block carries **no collateral
    /// at all** - a tracker fetched by a browser cannot take an antivirus's update
    /// service offline, because the filter names the browser.
    ///
    /// That is not a hypothetical improvement. It is the exact failure this project
    /// spent a fortnight on, and the reason 0.99.87 had to give away enforcement to
    /// stop it.
    ///
    /// The label is passed in rather than built here, so a domain-derived block can
    /// say which domain it came from instead of only naming an address.</summary>
    public List<ulong> AddAppRemoteIpBlock(string exePath, string address, string? label = null)
    {
        if (!ProtectionOn.Invoke()) return new List<ulong>();
        var ids = new List<ulong>(2);
        EnsureReady();
        if (!System.Net.IPAddress.TryParse(address, out var ip)) return ids;
        string name = label ?? ("Entity block: " + address);

        IntPtr appIdPtr = GetAppId(exePath, out FWP_BYTE_BLOB blob);
        try
        {
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                TryAdd(ids, () => AddAppRangeBlockFilterV4(
                    FWPM_LAYER_ALE_AUTH_CONNECT_V4, blob, address, 32, name));
            }
            else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                byte[] addr16 = ip.GetAddressBytes();
                if (addr16.Length == 16)
                    TryAdd(ids, () => AddAppRangeBlockFilterV6(
                        FWPM_LAYER_ALE_AUTH_CONNECT_V6, blob, addr16, 128, name));
            }
        }
        finally { FreeAppId(appIdPtr); }
        return ids;
    }

    /// <summary>A 2-condition block filter: (app == X) AND (remote IPv4 in base/prefix).</summary>
    private ulong AddAppRangeBlockFilterV4(Guid layer, FWP_BYTE_BLOB appIdBlob, string baseAddress, byte prefix, string name)
    {
        var maskStruct = new FWP_V4_ADDR_AND_MASK
        {
            addr = IpToHost(baseAddress),
            mask = prefix == 0 ? 0 : 0xFFFFFFFF << (32 - prefix)
        };
        IntPtr blobPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_BYTE_BLOB>());
        IntPtr maskPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_V4_ADDR_AND_MASK>());
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condArr = Marshal.AllocHGlobal(condSize * 2);
        try
        {
            Marshal.StructureToPtr(appIdBlob, blobPtr, false);
            Marshal.StructureToPtr(maskStruct, maskPtr, false);
            var appCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_ALE_APP_ID,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_BYTE_BLOB_TYPE, value = (ulong)blobPtr.ToInt64() }
            };
            var rangeCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_V4_ADDR_MASK, value = (ulong)maskPtr.ToInt64() }
            };
            Marshal.StructureToPtr(appCond, condArr, false);
            Marshal.StructureToPtr(rangeCond, IntPtr.Add(condArr, condSize), false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags | FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 2,
                filterCondition = condArr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condArr);
            Marshal.FreeHGlobal(maskPtr);
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    /// <summary>A 2-condition block filter: (app == X) AND (remote IPv6 in base/prefix).</summary>
    private ulong AddAppRangeBlockFilterV6(Guid layer, FWP_BYTE_BLOB appIdBlob, byte[] addr16, byte prefix, string name)
    {
        var v6 = new FWP_V6_ADDR_AND_MASK { addr = addr16, prefixLength = prefix };
        IntPtr blobPtr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_BYTE_BLOB>());
        IntPtr v6Ptr = Marshal.AllocHGlobal(Marshal.SizeOf<FWP_V6_ADDR_AND_MASK>());
        int condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
        IntPtr condArr = Marshal.AllocHGlobal(condSize * 2);
        try
        {
            Marshal.StructureToPtr(appIdBlob, blobPtr, false);
            Marshal.StructureToPtr(v6, v6Ptr, false);
            var appCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_ALE_APP_ID,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_BYTE_BLOB_TYPE, value = (ulong)blobPtr.ToInt64() }
            };
            var rangeCond = new FWPM_FILTER_CONDITION0
            {
                fieldKey = FWPM_CONDITION_IP_REMOTE_ADDRESS,
                matchType = FWP_MATCH_EQUAL,
                conditionValue = new FWP_CONDITION_VALUE0 { type = FWP_V6_ADDR_MASK, value = (ulong)v6Ptr.ToInt64() }
            };
            Marshal.StructureToPtr(appCond, condArr, false);
            Marshal.StructureToPtr(rangeCond, IntPtr.Add(condArr, condSize), false);

            var filter = new FWPM_FILTER0
            {
                layerKey = layer,
                subLayerKey = SublayerKey,
                flags = FilterFlags | FWPM_FILTER_FLAG_CLEAR_ACTION_RIGHT,
                weight = new FWP_VALUE0 { type = FWP_UINT8, value = AppBlockWeight },
                numFilterConditions = 2,
                filterCondition = condArr,
                action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
                displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
            };
            uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
            if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
            return id;
        }
        finally
        {
            Marshal.FreeHGlobal(condArr);
            Marshal.FreeHGlobal(v6Ptr);
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    /// <summary>
    /// The default-deny floor: no conditions, so it matches every connection.
    ///
    /// NO CLEAR_ACTION_RIGHT here, unlike every other block. Veto exists so a
    /// block the user asked for cannot be overridden by some other product's
    /// permit - which is right for "block this application" and wrong for a
    /// filter that matches everything. An orphaned copy of this one, with veto,
    /// is a machine nothing on earth can un-block.
    ///
    /// It does not need veto to do its job. GunWall's own app permits outrank it
    /// by weight inside this sublayer (AppPermitWeight 0x0B against
    /// StrictBaseWeight 0x08), and a block in any sublayer already wins over
    /// permits elsewhere without it. Veto only widened the blast radius.
    /// </summary>
    private ulong AddGlobalBlockFilter(Guid layer, byte weight, string name)
    {
        var filter = new FWPM_FILTER0
        {
            layerKey = layer,
            subLayerKey = SublayerKey,
            flags = FilterFlags,
            weight = new FWP_VALUE0 { type = FWP_UINT8, value = weight },
            numFilterConditions = 0,
            filterCondition = IntPtr.Zero,
            action = new FWPM_ACTION0 { type = FWP_ACTION_BLOCK },
            displayData = new FWPM_DISPLAY_DATA0 { name = name, description = name }
        };

        uint r = FwpmFilterAdd0(_engine, ref filter, IntPtr.Zero, out ulong id);
        if (r != ERROR_SUCCESS) throw new WfpException(nameof(FwpmFilterAdd0), r);
        return id;
    }

    private void EnsureReady()
    {
        if (!_initialized) Initialize();
    }

    public void Dispose()
    {
        if (_engine != IntPtr.Zero)
        {
            FwpmEngineClose0(_engine);
            _engine = IntPtr.Zero;
        }
        _initialized = false;
        GC.SuppressFinalize(this);
    }
}
