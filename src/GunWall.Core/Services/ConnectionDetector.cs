using System.IO;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>
/// What the detector needs from the firewall. FirewallManager implements it; the
/// bench tests a fake, so the decisions below are proven without Windows.
/// </summary>
public interface IDetectionPolicy
{
    bool AlertsEnabled { get; }
    bool StrictMode { get; }
    /// <summary>Allow Windows' core processes without asking (0.99.195).</summary>
    bool AutoAllowCoreWindows { get; }
    bool IsBlocked(string exePath);
    bool IsAllowed(string exePath);
    bool IsSilent(string exePath);
    bool MarkKnown(string exePath);
    /// <summary>A newer version of a program the user already decided on, in a
    /// version-named folder (0.99.227): gives it the same rule and returns true, so
    /// it is not asked about again. See FirewallManager.AdoptUpdatedVersion.</summary>
    bool AdoptUpdatedVersion(string exePath);
    /// <summary>True when <paramref name="exePath"/> is the same file as a blocked
    /// program in another folder and was blocked too (0.99.235).</summary>
    bool AdoptIdenticalBlocked(string exePath);
    /// <summary>True once for a program the user removed from the list since it was
    /// last asked about (0.99.239): it is to be asked about again this session.</summary>
    bool TakeForgotten(string exePath);
    void SeedKnownApps(IEnumerable<string> exePaths);
    string? ApplyEntityBlocks(string appPath, string remoteIp);
    string ExplainVerdict(string exePath, string remoteAddress, int remotePort,
                          string protocol, bool outbound, out bool blocked);
    /// <summary>The GunWall block that stops this for every program, allowed ones too, or null (0.99.274).</summary>
    string? BlockForEveryProgram(int remotePort, string protocol);
    /// <summary>The name of the blocked device at this address, or null (0.99.279).</summary>
    string? BlockedDeviceAt(string address);
    /// <summary>Windows was refused a network drive at this address by a public network (0.99.275).</summary>
    void DriveRefused(string address);
    void LogPacketToFile(DateTime time, bool blocked, string app, string protocol,
                         string direction, string remote, string exePath);
    /// <summary>The display name of an allowed rule whose program file is named
    /// <paramref name="fileName"/> (any folder), or null (0.99.234.2).</summary>
    string? AllowedAppNamed(string fileName);
    /// <summary>Any folder is allowed (0.99.241) - so the poll looks at undecided
    /// programs even with popups turned off.</summary>
    bool HasAllowedFolders { get; }
    /// <summary>A program with no rule inside an allowed folder: given an allow rule,
    /// true, and not asked about (0.99.241).</summary>
    bool AdoptFolderAllowed(string exePath);
    /// <summary>Outside its hours (0.99.263): blocked, so there is nothing to ask. A new
    /// version takes over the hours of the one before here.</summary>
    bool OutsideHours(string exePath);
}

/// <summary>An undecided application to ask the user about.</summary>
public sealed record PromptRequest(string ProcessName, string ExePath, string RemoteAddress,
                                   int RemotePort, string Protocol, DateTime Time);

/// <summary>Something GunWall decided on its own (0.99.241): a program in an allowed
/// folder allowed, a temporary allow ended. Shown in the activity feed, counted in the
/// "while you were away" summary and listed under Recent in the tray menu.</summary>
public sealed record AutoDecision(string ProcessName, string ExePath, string What);

/// <summary>One Packet Log row: GunWall's verdict for a kernel event, and why.</summary>
public sealed record PacketVerdict(string AppName, string ExePath, string Protocol,
                                   string Direction, string RemoteEndpoint, bool Blocked,
                                   string Reason);

/// <summary>Everything one detection pass decided. The window only displays it.</summary>
public sealed class DetectionResult
{
    public List<NetActivityEvent> Activity { get; } = new();
    public PacketVerdict? Packet { get; set; }
    public List<PromptRequest> Prompts { get; } = new();
    /// <summary>Windows core processes to allow without a popup (0.99.195): the
    /// setting is on and the path is one of CoreWindowsProcesses.</summary>
    public List<PromptRequest> AutoAllow { get; } = new();
    /// <summary>Apps seen on the network for the first time (monitoring mode).</summary>
    public List<string> FirstSeen { get; } = new();
    /// <summary>The window should try to show the next queued prompt: a prompt was
    /// added (event path), or the poll reached its prompting pass. Same points at
    /// which the window called ShowNextAlert before this moved.</summary>
    public bool ShowQueued { get; set; }
    /// <summary>Things to tell the user (0.99.234.2): an allowed app that cannot
    /// connect because Microsoft Edge WebView2, which it connects through, is blocked.</summary>
    public List<UpkeepNotice> Notices { get; } = new();
    /// <summary>Decisions made without asking (0.99.241).</summary>
    public List<AutoDecision> Decisions { get; } = new();
    /// <summary>Holds something said once - a question, a notice, a decision - so it must
    /// reach the window however busy the network is.</summary>
    internal bool MustArrive => Prompts.Count > 0 || Notices.Count > 0 || Decisions.Count > 0;
}

/// <summary>
/// The approval pipeline: which applications to ask about, which connections to
/// block for a country / ASN rule, and what the Packet Log says (0.99.191, service
/// split stage 1b). Moved out of the window unchanged, so a background service can
/// run the same decisions later and send the prompts to the window.
///
/// Two inputs, as before: the kernel event path (one connection, as it happens)
/// and the 300 ms poll (every connection). Both share one prompted-this-session
/// set, so an app asked about by one is never asked again by the other.
///
/// Not thread-safe: call from one thread. Today that is the window's UI thread,
/// exactly where this logic ran before it moved.
/// </summary>
public sealed class ConnectionDetector
{
    /// <summary>The kernel dropped it and no rule ExplainVerdict knows says why.</summary>
    public const string BlockedElsewhere = "Blocked by something else - another GunWall block or other software";
    /// <summary>The reason for a network drive refused on a public network (0.99.274).</summary>
    public const string PublicDrive = "Public network \u2014 network drives are off until you mark it as home";

    private readonly IDetectionPolicy _fw;
    private readonly string _self;
    private readonly string? _system32;
    private readonly HashSet<string> _prompted = new(StringComparer.OrdinalIgnoreCase);
    private bool _knownSeeded;
    private readonly Func<IReadOnlyList<string>> _webViewHosts;
    /// <summary>Hosts already told about this session: once each, not per packet.</summary>
    private readonly HashSet<string> _webViewWarned = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>When the WebView2 hosts were last read (DateTime ticks). Reading them
    /// opens every WebView2 process, so a burst of drops reads them once.</summary>
    private long? _webViewCheckedTicks;
    public static readonly TimeSpan WebViewCheckEvery = TimeSpan.FromSeconds(10);

    /// <param name="webViewHosts">The programs running WebView2 now (file names);
    /// SharedRuntimes.WebView2Hosts unless a bench passes its own.</param>
    public ConnectionDetector(IDetectionPolicy firewall, string? selfPath, string? system32Dir = null,
                              Func<IReadOnlyList<string>>? webViewHosts = null)
    {
        _fw = firewall;
        _self = selfPath ?? "";
        _system32 = system32Dir;
        _webViewHosts = webViewHosts ?? SharedRuntimes.WebView2Hosts;
    }

    /// <summary>A blocked WebView2 connection: names each ALLOWED app it was working
    /// for, once per session. The user allowed that app and sees it fail; the block
    /// that causes it is on a program they may not connect with the app at all.</summary>
    private void WarnBlockedWebView(DetectionResult r, DateTime now)
    {
        if (_webViewCheckedTicks is long last && now.Ticks - last < WebViewCheckEvery.Ticks) return;
        _webViewCheckedTicks = now.Ticks;
        IReadOnlyList<string> hosts;
        try { hosts = _webViewHosts(); } catch { return; }
        foreach (var host in hosts)
        {
            string? name = _fw.AllowedAppNamed(host);
            if (name == null || !_webViewWarned.Add(host)) continue;
            r.Notices.Add(new UpkeepNotice("warn",
                $"{name} cannot connect: Microsoft Edge WebView2 is blocked",
                $"{name} is allowed, but it connects through Microsoft Edge WebView2 (msedgewebview2.exe), "
                + "which is blocked. Every app built on WebView2 shares that one program, so "
                + $"{name} stays offline until it is allowed: Applications, msedgewebview2, Allow.",
                "rules"));
            r.Activity.Add(new NetActivityEvent { ProcessName = name, Detail = "cannot connect - Microsoft Edge WebView2 is blocked" });
        }
    }

    /// <summary>A program in an allowed folder: allowed, said in the activity feed and
    /// passed on as a decision (0.99.241). False when no folder covers it.</summary>
    private bool AdoptFolder(DetectionResult r, string name, string path)
    {
        if (!_fw.HasAllowedFolders || !_fw.AdoptFolderAllowed(path)) return false;
        r.Activity.Add(new NetActivityEvent { ProcessName = name, Detail = "in an allowed folder - allowed without asking" });
        r.Decisions.Add(new AutoDecision(name, path, "allowed - in an allowed folder"));
        return true;
    }

    /// <summary>Either a popup or, for a Windows core process with the setting on,
    /// an automatic allow. Called once per app per session.</summary>
    private void Ask(DetectionResult r, PromptRequest q)
    {
        if (_fw.AdoptUpdatedVersion(q.ExePath))
        {
            r.Activity.Add(new NetActivityEvent { ProcessName = q.ProcessName, Detail = "updated - kept the rule for its previous version" });
            return;
        }
        if (_fw.AdoptIdenticalBlocked(q.ExePath))
        {
            r.Activity.Add(new NetActivityEvent { ProcessName = q.ProcessName, Detail = "same file in a new folder - kept your block rule" });
            return;
        }
        if (_fw.AutoAllowCoreWindows && CoreWindowsProcesses.IsCore(q.ExePath, _system32))
            r.AutoAllow.Add(q);
        else
            r.Prompts.Add(q);
    }

    private bool IsSelf(string path) =>
        string.Equals(path, _self, StringComparison.OrdinalIgnoreCase);

    /// <summary>A mode change re-prompts for every undecided app.</summary>
    public void ResetPrompts() => _prompted.Clear();

    /// <summary>
    /// Whether to ask about this program now: the first time this session, or once
    /// more after it was removed from the list. The "removed" mark is taken FIRST,
    /// every time (0.99.240): it used to be read only when the program had been asked
    /// about before, so a program forgotten before it was ever asked kept its mark,
    /// the kernel event asked, and the next poll asked again - two popups for msedge
    /// a quarter of a second apart (2026-11-16 17:23:29).
    /// </summary>
    private bool ShouldAsk(string path)
    {
        bool forgotten = _fw.TakeForgotten(path);
        bool first = _prompted.Add(path);
        return first || forgotten;
    }

    /// <summary>An app already asked about by other means - a prompt the background
    /// service queued while the window was closed (0.99.199) - so detection does not
    /// ask again this session. False if it was already marked.</summary>
    public bool MarkPrompted(string exePath) => !string.IsNullOrEmpty(exePath) && _prompted.Add(exePath);

    /// <summary>The kernel event path: one filtered connection.</summary>
    /// <param name="dropped">The kernel's verdict; null when it gave none, and then
    /// GunWall's own rules answer.</param>
    /// <param name="direction">"Out", "In", or "\u2014" when it is not known.</param>
    public DetectionResult OnKernelEvent(string appPath, string? remoteAddress, int remotePort,
                                         string protocol, bool? dropped, DateTime now,
                                         string direction = "Out")
    {
        var r = new DetectionResult();
        if (string.IsNullOrEmpty(appPath) || IsSelf(appPath)) return r;

        string appName = ShownName.Safe(Path.GetFileNameWithoutExtension(appPath));
        string remote = remoteAddress ?? "";
        // Always permitted, and never asked about: the poll skips it as well. Seen here
        // since allowed connections arrive (0.99.257).
        if (dropped != true && System.Net.IPAddress.TryParse(remote, out var ip) && System.Net.IPAddress.IsLoopback(ip)) return r;

        // Activity feed: every event, drop or allow.
        string verb = dropped == true ? "blocked" : direction == "In" ? "connection from" : "connected to";
        string where = remote.Length == 0 ? "" : $" {remote}:{remotePort}";
        r.Activity.Add(new NetActivityEvent { ProcessName = appName, Detail = $"{verb}{where} ({protocol})" });

        // Packet Log: verdict and reason from GunWall's own rule state, the same
        // precedence the engine enforces.
        string reason = _fw.ExplainVerdict(appPath, remote, remotePort, protocol,
                                           outbound: direction != "In", out bool blocked);

        // Where GunWall's opinion and the kernel's record disagree, the
        // disagreement is the useful fact, and the row shows what happened. Dropped,
        // but not by a rule ExplainVerdict knows: a public network or a system rule, else
        // a country, domain, scope or address block of GunWall's, or other software (Windows Firewall, an antivirus, a
        // VPN client). Allowed against a block rule: a filter is missing or outranked.
        // Allowed without any rule: core networking and system rules do that.
        if (dropped == true && !blocked)
        {
            blocked = true;
            reason = (direction == "In" ? null : _fw.BlockForEveryProgram(remotePort, protocol)) ?? BlockedElsewhere;
            // Windows opens its drives itself; another program on these ports is not a drive.
            if (reason == PublicDrive && appPath == CoreWindowsProcesses.SystemProcess) _fw.DriveRefused(remote);
        }
        else if (dropped == false && blocked)
        {
            blocked = false;
            reason = reason.StartsWith("Zero-Trust", StringComparison.Ordinal) || reason.StartsWith("Lockdown", StringComparison.Ordinal)
                ? "Allowed by a system rule or core Windows networking"
                : reason + " (kernel allowed it - filter may be missing)";
        }
        r.Packet = new PacketVerdict(appName, appPath, protocol, direction,
            remote.Length == 0 ? "—" : $"{remote}:{remotePort}", blocked, reason);
        _fw.LogPacketToFile(now, blocked, appName, protocol, direction,
            remote.Length == 0 ? "" : $"{remote}:{remotePort}", appPath);

        // Country / continent / ASN rules: reactive, nothing while protection is off.
        string? entReason = _fw.ApplyEntityBlocks(appPath, remote);
        if (entReason != null)
            r.Activity.Add(new NetActivityEvent { ProcessName = appName, Detail = $"blocked {remote} ({entReason})" });

        // WebView2 blocked while an allowed app depends on it (0.99.234.2).
        if (dropped == true && SharedRuntimes.IsWebView2(appPath) && _fw.IsBlocked(appPath))
            WarnBlockedWebView(r, now);

        // Approval: prompt once for an undecided app, and only when protection is
        // on - monitoring mode observes silently.
        if (_fw.IsBlocked(appPath) || _fw.IsAllowed(appPath) || _fw.IsSilent(appPath)) return r;
        if (!_fw.StrictMode) return r;
        if (_fw.OutsideHours(appPath)) return r;
        if (_fw.BlockedDeviceAt(remote) != null) return r;   // an answer would change nothing
        // An allowed folder answers before any popup, and with popups off (0.99.241).
        if (AdoptFolder(r, appName, appPath)) return r;
        if (!_fw.AlertsEnabled) return r;
        if (!ShouldAsk(appPath)) return r;
        Ask(r, new PromptRequest(appName, appPath, remote, remotePort, protocol, now));
        r.ShowQueued = true;
        return r;
    }

    /// <summary>The 300 ms poll: every current connection.</summary>
    public DetectionResult OnPoll(List<ConnectionInfo> conns,
                                  Dictionary<int, (string Name, string Path)> procs, DateTime now)
    {
        var r = new DetectionResult();
        DetectNewApps(conns, procs, now, r);
        ApplyEntityBlocks(conns, procs, r);
        return r;
    }

    private void DetectNewApps(List<ConnectionInfo> conns,
                               Dictionary<int, (string Name, string Path)> procs,
                               DateTime now, DetectionResult r)
    {
        bool strict = _fw.StrictMode;

        // Monitoring mode (allow by default) seeds what is already running, so it
        // does not announce everything at once. Zero Trust prompts for every
        // undecided app, so it never seeds.
        if (!strict && !_knownSeeded)
        {
            _knownSeeded = true;
            var seed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in conns)
            {
                if (c.RemoteAddress is "127.0.0.1" or "::1") continue;
                if (procs.TryGetValue(c.ProcessId, out var p) && !string.IsNullOrEmpty(p.Path))
                    seed.Add(p.Path);
            }
            _fw.SeedKnownApps(seed);
            return;
        }

        // With popups off the poll still runs for allowed folders (0.99.241).
        bool alerts = _fw.AlertsEnabled;
        if (!alerts && !(strict && _fw.HasAllowedFolders)) return;
        if (alerts) r.ShowQueued = true;

        // One search of the rules per program (0.99.246): a browser's 60 connections
        // asked the same three questions 60 times, on every poll.
        var decided = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in conns)
        {
            if (c.RemoteAddress is "127.0.0.1" or "::1") continue;   // loopback is always permitted
            if (!procs.TryGetValue(c.ProcessId, out var proc)) continue;
            if (string.IsNullOrEmpty(proc.Path) || IsSelf(proc.Path)) continue;
            if (strict && _fw.BlockedDeviceAt(c.RemoteAddress) != null) continue;   // its other connections still ask

            // A decided app never prompts again.
            if (!decided.TryGetValue(proc.Path, out bool known))
                decided[proc.Path] = known = _fw.IsBlocked(proc.Path) || _fw.IsAllowed(proc.Path) || _fw.IsSilent(proc.Path);
            if (known) continue;

            if (strict)
            {
                decided[proc.Path] = true;   // one answer covers its other connections
                if (_fw.OutsideHours(proc.Path)) continue;
                if (AdoptFolder(r, proc.Name, proc.Path)) continue;
                if (!alerts) continue;
                // Zero Trust: already blocked by default-deny; ask once per session.
                if (!ShouldAsk(proc.Path)) continue;
            }
            else
            {
                if (!alerts) continue;
                // Monitoring: record first activity, never prompt.
                if (!string.IsNullOrEmpty(c.RemoteAddress) && c.RemoteAddress is not ("0.0.0.0" or "::"))
                    if (_fw.MarkKnown(proc.Path))
                        r.FirstSeen.Add(proc.Path);
                continue;
            }

            string remote = c.RemoteAddress;
            if (remote is "0.0.0.0" or "::") remote = "";   // unbound -> pending
            Ask(r, new PromptRequest(proc.Name, proc.Path, remote ?? "", c.RemotePort, c.Protocol, now));
        }
    }

    /// <summary>Polling-path country / ASN enforcement. Runs beside the event path;
    /// the firewall manager dedups per app and address, so a connection seen by
    /// both costs no extra filter work.</summary>
    private void ApplyEntityBlocks(List<ConnectionInfo> conns,
                                   Dictionary<int, (string Name, string Path)> procs,
                                   DetectionResult r)
    {
        foreach (var c in conns)
        {
            if (string.IsNullOrEmpty(c.RemoteAddress)) continue;
            if (c.RemoteAddress is "127.0.0.1" or "::1" or "0.0.0.0" or "::") continue;
            if (!procs.TryGetValue(c.ProcessId, out var p) || string.IsNullOrEmpty(p.Path)) continue;
            if (IsSelf(p.Path)) continue;
            string? reason = _fw.ApplyEntityBlocks(p.Path, c.RemoteAddress);
            if (reason != null)
                r.Activity.Add(new NetActivityEvent
                {
                    ProcessName = ShownName.Safe(Path.GetFileNameWithoutExtension(p.Path)),
                    Detail = $"blocked {c.RemoteAddress} ({reason})"
                });
        }
    }
}
