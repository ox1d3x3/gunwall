using System.Collections;
using System.Text.Json;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>One line of the preview. Looser: it can let through what is stopped today.</summary>
public sealed record ProfileChange(string Group, string Name, string Change, bool Looser = false, string Detail = "");

/// <summary>
/// What a profile would change here, shown before it replaces the one in use (0.99.271).
/// A property nobody described is still shown, by its own name: only what <see cref="LeftOut"/>
/// names is not.
/// </summary>
public static class ProfilePreview
{
    public const string Protection = "Protection", Programs = "Programs", Rules = "Rules", Blocklists = "Blocklists", Other = "Other settings";
    public static readonly string[] Groups = { Protection, Programs, Rules, Blocklists, Other };

    /// <summary>What an import does not take from the file, or what is not a choice of anybody.
    /// The look of the window belongs to each Windows user and is not taken either.</summary>
    public static readonly HashSet<string> LeftOut = new HashSet<string>(typeof(UiPrefsData).GetProperties().Select(p => p.Name))
    {
        // ImportProfile keeps this PC's own.
        "PendingUpdateVersion", "PendingUpdatePath", "DnsRedirectActive", "DnsGamingSession", "DnsSavedAdapters",
        "KnownNetworks", "DeviceAddresses", "HoursZone", "SnoozeUntilUtc", "SnoozeRestoresProtection",
        // Numbers of filters in Windows, made again for the new rules. Blocklists: versions up to 0.24.
        "LockdownFilterIds", "StrictFilterIds", "SelfFilterIds", "BlocklistFilterIds", "NetworkFilterIds",
        "EntityReactiveFilters", "BlocklistWfpFilters", "Blocklists",
        // When something last happened.
        "LastRunVersion", "FirstRunCompleted", "ReviewWindowPending", "CustomBlocklistImportedUtc",
        "GeoIpLastRefreshUtc", "OuiLastRefreshUtc", "GeoIpLastRefreshResult", "OuiLastRefreshResult",
        "LastUpdateCheckUtc", "LastUpdateCheckResult",
    };

    /// <summary>The same inside a rule: numbers, state of the moment, and the name and date it was saved under.</summary>
    private static readonly string[] RuleState = { "FilterIds", "Applied", "HoursOn", "UntilUtc", "Id", "DisplayName", "CreatedUtc" };

    /// <summary>Compared one by one below, not as a value or a number of entries.</summary>
    private static readonly HashSet<string> Described = new()
    {
        "StrictMode", "Rules", "TempBlocks", "ScopeFilters", "P2pApps", "ProgramHours", "AccessPolicies", "CustomRules",
        "SystemRules", "Blocklist", "EntityRules", "BlockedServices", "AllowedFolders", "EnabledBlocklists",
        "BlocklistExclusions", "VirusTotalApiKey", "BlockedDevices",
    };

    private static readonly Dictionary<string, (string Group, string Label)> Labels = new()
    {
        ["LockdownEngaged"] = (Protection, "Lockdown"),
        ["ProtectSettings"] = (Protection, "Protect settings"),
        ["NetworkModesEnabled"] = (Protection, "Rules by network"),
        ["TamperWatchEnabled"] = (Protection, "Watch for tampering"),
        ["ExperimentalEvents"] = (Protection, "Kernel event detection"),
        ["DnsProvider"] = (Protection, "Filtering DNS"),
        ["DnsResolverUpstream"] = (Protection, "DNS server of the resolver"),
        ["DnsDohUrl"] = (Protection, "Encrypted DNS address"),
        ["DnsDohFallback"] = (Protection, "Fall back to plaintext DNS"),
        ["DnsBlockCloakedCnames"] = (Protection, "Block cloaked names"),
        ["DnsObserveSystemLookups"] = (Protection, "Watch system DNS lookups"),
        ["DnsResolverPort"] = (Protection, "Port of the resolver"),
        ["PopupDefaultAllow"] = (Protection, "Allow when a popup times out"),
        ["PopupTimeoutSeconds"] = (Protection, "Popup stays open for (seconds)"),
        ["AutoAllowCoreWindows"] = (Protection, "Allow core Windows processes without asking"),
        ["AlertsEnabled"] = (Protection, "Ask about new programs"),
        ["KnownApps"] = (Programs, "Programs already asked about"),
        ["DnsResolverBlocklist"] = (Blocklists, "Names blocked by the resolver"),
        ["CustomBlocklistPath"] = (Blocklists, "File of the custom list"),
        ["SiteNoticesOn"] = (Blocklists, "Tell me when a list blocks a site"),
        ["UploadAlertMB"] = (Other, "Upload alert above (MB per hour)"),
        ["AppNotes"] = (Other, "Notes on programs"),
        ["DeviceNotes"] = (Other, "Names of devices"),
        ["VtCache"] = (Other, "VirusTotal results kept"),
        ["RuleProfiles"] = (Other, "Rule profiles"),
        ["ActiveProfile"] = (Other, "Active rule profile"),
        ["RunAtStartup"] = (Other, "Run GunWall when Windows starts"),
        ["HashesEnabled"] = (Other, "Keep a hash with each rule"),
        ["EventLogEnabled"] = (Other, "Windows Event Log"),
        ["PacketFileLogging"] = (Other, "Packet log file"),
        ["EtwMeterEnabled"] = (Other, "Precise data metering"),
        ["FullscreenSilent"] = (Other, "Silence popups in fullscreen"),
        ["GroupPrompts"] = (Other, "Show waiting apps in one window"),
        ["MaxLogEntries"] = (Other, "Live log rows to keep"),
        ["MaxLogFileMB"] = (Other, "Rotate the log file at (MB)"),
        ["KeepUnusedApps"] = (Other, "Keep unused apps in the list"),
        ["AutoBackup"] = (Other, "Back up on each launch"),
        ["GeoIpMode"] = (Other, "Country data from"),
        ["GeoIpApiUrl"] = (Other, "Country data server"),
        ["DbAutoRefresh"] = (Other, "Keep databases up to date"),
        ["DbRefreshHours"] = (Other, "Hours between database updates"),
        ["AutoUpdateCheck"] = (Other, "Check for updates"),
        ["UpdateCheckDays"] = (Other, "Days between update checks"),
        ["AutoUpdateDownload"] = (Other, "Download updates"),
    };

    /// <summary>Looser when switched on; when switched off; whatever the new value is. As the
    /// access tags of IEngine have it.</summary>
    private static readonly HashSet<string>
        LooserOn = new() { "PopupDefaultAllow", "AutoAllowCoreWindows", "DnsDohFallback" },
        LooserOff = new() { "LockdownEngaged", "ProtectSettings", "NetworkModesEnabled", "TamperWatchEnabled", "ExperimentalEvents",
                            "DnsBlockCloakedCnames", "DnsObserveSystemLookups", "HashesEnabled" },
        LooserAny = new() { "DnsProvider", "DnsResolverUpstream", "DnsDohUrl", "GeoIpMode", "GeoIpApiUrl" };

    private static readonly Dictionary<string, string> Scopes = new()
    {
        ["local"] = "Block device-local (loopback)", ["lan"] = "Block local network (LAN)", ["incoming"] = "Block incoming connections",
        ["server"] = "Block server / listening sockets", ["internet"] = "Block Internet (allow LAN only)",
    };

    private static readonly JsonSerializerOptions Values = new() { IgnoreReadOnlyProperties = true };

    public static List<ProfileChange> Compare(StoreData now, StoreData file, DateTime utc)
    {
        var rows = new List<ProfileChange>();
        void Add(string group, string name, string change, bool looser = false, string detail = "") =>
            rows.Add(new(group, Short(name), Short(change), looser, Short(detail)));
        // Entries that are there or not. block: it stops something, so without it GunWall is looser.
        void Entries(string group, IEnumerable<string> a, IEnumerable<string> b, bool block, Func<string, string> name, string gone, string come, string detail = "")
        {
            var (x, y) = (Set(a), Set(b));
            foreach (var k in x.Except(y, x.Comparer)) Add(group, name(k), gone, block, detail);
            foreach (var k in y.Except(x, x.Comparer)) Add(group, name(k), come, !block, detail);
        }

        string was = now.StrictMode ? "On" : now.SnoozeUntilUtc != null && now.SnoozeRestoresProtection ? "Paused" : "Off";
        string will = OnOff(file.StrictMode);
        if (was != will) Add(Protection, "Protection", Arrow(was, will), !file.StrictMode);

        ComparePrograms(now, file, utc, Add);

        CompareCustomRules(now.CustomRules, file.CustomRules, Add);
        foreach (bool block in new[] { true, false })
            Entries(Rules, now.SystemRules.Keys.Where(k => Blocks(k) == block), file.SystemRules.Keys.Where(k => Blocks(k) == block), block, SystemRuleName, "On \u2192 Off", "Off \u2192 On", "System rule");
        Entries(Rules, now.Blocklist, file.Blocklist, true, k => k, "Removed", "Added", "IP blocklist");
        Entries(Rules, now.BlockedServices.Keys, file.BlockedServices.Keys, true, k => k, "Blocked \u2192 Not blocked", "Not blocked \u2192 Blocked", "Windows service");
        var devices = now.BlockedDevices.Concat(file.BlockedDevices).DistinctBy(d => d.Mac).ToDictionary(d => d.Mac, d => d.Name);
        Entries(Rules, now.BlockedDevices.Select(d => d.Mac), file.BlockedDevices.Select(d => d.Mac), true, k => devices[k], "Blocked \u2192 Not blocked", "Not blocked \u2192 Blocked", "Device on the network");
        Entries(Rules, now.AllowedFolders, file.AllowedFolders, false, k => k, "Removed", "Added", "Allowed folder");
        CompareCountries(now.EntityRules, file.EntityRules, Add);

        Entries(Blocklists, now.EnabledBlocklists, file.EnabledBlocklists, true, ListName, "On \u2192 Off", "Off \u2192 On");
        foreach (var key in now.BlocklistExclusions.Keys.Union(file.BlocklistExclusions.Keys).Order(StringComparer.Ordinal))
        {
            var (x, y) = (Set(now.BlocklistExclusions.GetValueOrDefault(key)), Set(file.BlocklistExclusions.GetValueOrDefault(key)));
            if (x.SetEquals(y)) continue;
            var more = y.Except(x, x.Comparer).ToList();
            Add(Blocklists, "Exceptions in " + ListName(key), Counts(x.Count, y.Count), more.Count > 0,
                more.Count == 0 ? "" : "No longer blocked: " + string.Join(", ", more.Take(5)) + (more.Count > 5 ? $" and {more.Count - 5:N0} more" : ""));
        }

        // Never its value, which is a secret even while it is encrypted.
        if (now.VirusTotalApiKey != file.VirusTotalApiKey)
            Add(Other, "VirusTotal key", now.VirusTotalApiKey.Length == 0 ? "Added" : file.VirusTotalApiKey.Length == 0 ? "Removed" : "Replaced");

        foreach (var p in typeof(StoreData).GetProperties())
        {
            if (Described.Contains(p.Name) || LeftOut.Contains(p.Name)) continue;
            var (a, b) = (p.GetValue(now), p.GetValue(file));
            if (Whole(a) == Whole(b)) continue;
            var (group, label) = Labels.GetValueOrDefault(p.Name, (Other, p.Name));
            bool looser = LooserAny.Contains(p.Name) || LooserOn.Contains(p.Name) && b is true || LooserOff.Contains(p.Name) && b is false
                || p.Name == "PopupTimeoutSeconds" && file.PopupDefaultAllow
                || p.Name == "UploadAlertMB" && now.UploadAlertMB > 0 && (file.UploadAlertMB == 0 || file.UploadAlertMB > now.UploadAlertMB)
                || p.Name == "DnsResolverBlocklist" && now.DnsResolverBlocklist.Except(file.DnsResolverBlocklist, StringComparer.OrdinalIgnoreCase).Any();
            Add(group, label, a is IEnumerable and not string && b is IEnumerable ? Counts(Count(a), Count(b)) : Arrow(Text(a), Text(b)), looser);
        }

        return rows.OrderBy(r => Array.IndexOf(Groups, r.Group)).ThenByDescending(r => r.Looser)
                   .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Detail, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // ------------------------------------------------ programs
    private enum Kind { Rule, Limit, Exemption, Details }

    /// <summary>One thing said about a program. Whole decides whether it is the same, Shown what is written.</summary>
    private sealed record Fact(Kind Kind, string Shown, string Whole, int Freedom = 0);

    private static void ComparePrograms(StoreData now, StoreData file, DateTime utc, Action<string, string, string, bool, string> add)
    {
        var (a, b) = (Facts(now, utc), Facts(file, utc));
        foreach (var path in a.Keys.Union(b.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var (x, y) = (a.GetValueOrDefault(path) ?? new(), b.GetValueOrDefault(path) ?? new());
            foreach (var what in x.Keys.Union(y.Keys))
            {
                var (before, after) = (x.GetValueOrDefault(what), y.GetValueOrDefault(what));
                if (before?.Whole == after?.Whole) continue;
                var kind = (before ?? after)!.Kind;
                if (kind == Kind.Details && (before == null || after == null)) continue;   // the rule itself came or went
                string none = kind == Kind.Rule ? "No rule" : "Off";
                string change = kind == Kind.Details ? "Changed" : Arrow(before?.Shown ?? none, after?.Shown ?? none);
                bool looser = kind switch
                {
                    Kind.Rule => (after?.Freedom ?? 1) > (before?.Freedom ?? 1),
                    Kind.Limit => before != null,
                    Kind.Exemption => after != null,
                    _ => false,
                };
                string name = System.IO.Path.GetFileName(path);
                add(Programs, name.Length == 0 ? path : name, what.Length == 0 ? change : $"{what}: {change}", looser, path);
            }
        }
    }

    private static Dictionary<string, Dictionary<string, Fact>> Facts(StoreData d, DateTime utc)
    {
        var all = new Dictionary<string, Dictionary<string, Fact>>(StringComparer.OrdinalIgnoreCase);
        void Say(string path, string what, Fact fact)
        {
            if (!all.TryGetValue(path, out var one)) all[path] = one = new();
            one[what] = fact;
        }
        var timed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, until) in d.TempBlocks) timed[path] = until;
        foreach (var r in d.Rules)
        {
            bool allowed = r.Status == AppStatus.Allowed;
            // Over already: GunWall drops it at once, also when it comes with an import.
            if (allowed && r.AllowUntilUtc <= utc || timed.TryGetValue(r.ExecutablePath, out var end) && end <= utc) continue;
            string shown = !allowed ? "Blocked" : r.UntilRestart ? "Allowed until restart" : r.UntilExit ? "Allowed until it closes"
                : r.AllowUntilUtc is { } until ? $"Allowed until {At(until)}" : "Allowed";
            Say(r.ExecutablePath, "", new(Kind.Rule, shown, $"{r.Status} {r.UntilRestart} {r.UntilExit} {r.AllowUntilUtc:O}", !allowed ? 0 : r.IsTemporary ? 2 : 3));
            if (r.BypassBlocklists) Say(r.ExecutablePath, "Not held back by blocklists", new(Kind.Exemption, "On", ""));
            if (r.Silent) Say(r.ExecutablePath, "No notices", new(Kind.Exemption, "On", ""));
            Say(r.ExecutablePath, "Rule details", new(Kind.Details, "", Whole(r, "ExecutablePath", "Status", "UntilRestart", "UntilExit", "AllowUntilUtc", "BypassBlocklists", "Silent")));
        }
        foreach (var (path, until) in timed)
            if (until > utc) Say(path, "Block ends", new(Kind.Exemption, At(until), $"{until:O}"));
        foreach (var key in d.ScopeFilters.Keys)
            if (FirewallManager.IsDeclarativeScopeKey(key, out var path, out var scope)) Say(path, Scopes.GetValueOrDefault(scope, scope), new(Kind.Limit, "On", ""));
        foreach (var path in d.P2pApps) Say(path, "Block P2P / direct connections", new(Kind.Limit, "On", ""));
        foreach (var h in d.ProgramHours) Say(h.ExecutablePath, "Hours", new(Kind.Limit, h.Hours.Text, Whole(h, "ExecutablePath", "Blocked")));
        foreach (var (path, policy) in d.AccessPolicies)
            Say(path, "Access rules", new(Kind.Limit, $"{policy.Rules.Count}{(policy.DefaultBlock ? ", the rest blocked" : "")}", Whole(policy, "AppPath")));
        return all;
    }

    // ------------------------------------------------ rules
    /// <summary>By what a rule does, not by its id, which is another one on every PC.</summary>
    private static void CompareCustomRules(List<CustomRule> now, List<CustomRule> file, Action<string, string, string, bool, string> add)
    {
        static string Does(CustomRule r) => $"{r.ActionText} \u00B7 {r.DirectionText} \u00B7 {r.TargetText}{(r.Hours == null ? "" : " \u00B7 " + r.Hours.Text)}";
        static string Name(CustomRule r) => r.Name.Length > 0 ? r.Name : $"{r.ActionText} rule";
        // Whether going from one state to the other can let more through.
        static bool Looser(CustomRule r, bool was, bool will) => r.Block ? was && !will : !was && will;

        var (old, fresh) = (now.ToList(), file.ToList());
        foreach (var except in new[] { Array.Empty<string>(), new[] { "Enabled", "Name", "Protected" } })
            foreach (var r in old.ToList())
            {
                int i = fresh.FindIndex(o => Whole(o, except) == Whole(r, except));
                if (i < 0) continue;
                var same = fresh[i];
                fresh.RemoveAt(i); old.Remove(r);
                if (same.Enabled != r.Enabled) add(Rules, Name(same), Arrow(OnOff(r.Enabled), OnOff(same.Enabled)), Looser(r, r.Enabled, same.Enabled), Does(r));
                else if (except.Length > 0) add(Rules, Name(same), "Name or lock changed", false, Does(r));
            }
        foreach (var r in old) add(Rules, Name(r), "Removed", Looser(r, r.Enabled, false), Does(r));
        foreach (var r in fresh) add(Rules, Name(r), r.Enabled ? "Added" : "Added, off", Looser(r, false, r.Enabled), Does(r));
    }

    private static void CompareCountries(List<EntityRule> now, List<EntityRule> file, Action<string, string, string, bool, string> add)
    {
        Dictionary<string, EntityRule> By(List<EntityRule> rules) =>
            rules.GroupBy(r => Whole(r, "Enabled"), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.FirstOrDefault(r => r.Enabled) ?? g.First(), StringComparer.OrdinalIgnoreCase);
        var (a, b) = (By(now), By(file));
        foreach (var key in a.Keys.Union(b.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var (x, y) = (a.GetValueOrDefault(key), b.GetValueOrDefault(key));
            if (x?.Enabled == y?.Enabled) continue;
            string State(EntityRule? r) => r == null ? "No rule" : OnOff(r.Enabled);
            var one = (x ?? y)!;
            add(Rules, $"Block {one.TypeLabel} {one.Value}", Arrow(State(x), State(y)), x?.Enabled == true, "For " + (one.AppPath.Length == 0 ? "all apps" : one.AppPath));
        }
    }

    private static bool Blocks(string key) => SystemRuleCatalog.All.FirstOrDefault(p => p.Key == key)?.Block ?? true;
    private static string SystemRuleName(string key) =>
        SystemRuleCatalog.All.FirstOrDefault(p => p.Key == key) is { } p ? (p.Block ? p.Name : "Allow " + p.Name) : key;
    private static string ListName(string key) =>
        key == SiteBlock.Custom ? "Custom list" : BlocklistCatalog.All.FirstOrDefault(c => c.Key == key)?.Name ?? key;

    // ------------------------------------------------ values
    private static HashSet<string> Set(IEnumerable<string>? items) => new(items ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
    private static int Count(object list) => ((IEnumerable)list).Cast<object>().Count();
    private static string Counts(int a, int b) => a == b ? $"{a:N0}, changed" : $"{a:N0} \u2192 {b:N0}";
    /// <summary>A file may write a time with an offset, which RuleHours.At does not take.</summary>
    private static string At(DateTime until) => RuleHours.At(DateTime.SpecifyKind(until, DateTimeKind.Utc));
    private static string OnOff(bool on) => on ? "On" : "Off";
    private static string Arrow(string a, string b) => a == b ? "Changed" : $"{a} \u2192 {b}";
    private static string Text(object? v) => v is bool on ? OnOff(on) : v?.ToString() is { Length: > 0 } s ? s : "None";

    /// <summary>A value as text to compare: every property but the state of the moment, and lists in any order.</summary>
    private static string Whole(object? value, params string[] except)
    {
        if (value is IEnumerable list and not string)
            return string.Join("\n", list.Cast<object>().Select(o => JsonSerializer.Serialize(o, Values)).Order(StringComparer.Ordinal));
        var node = JsonSerializer.SerializeToNode(value, Values);
        if (node is System.Text.Json.Nodes.JsonObject o)
            foreach (var name in RuleState.Concat(except)) o.Remove(name);
        return node?.ToJsonString() ?? "";
    }

    /// <summary>The file may hold anything: no character that reorders a line, and no line without end.</summary>
    private static string Short(string s) => ShownName.Safe(s.Length > 200 ? s[..200] + "\u2026" : s);
}
