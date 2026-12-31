using System.IO;
using System.Text.Json;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>Another program holds the profile and does not let it go (0.99.273). It is not
/// damaged, so nothing may start, or save, without it.</summary>
public sealed class ProfileInUseException : IOException
{
    public ProfileInUseException(string file, Exception inner)
        : base($"another program is holding GunWall's profile ({file}). Nothing was changed.", inner) { }

    /// <summary>ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION (winerror.h).</summary>
    public static bool Is(IOException ex) => (ex.HResult & 0xFFFF) is 32 or 33;
}

/// <summary>
/// Persists firewall rules and lockdown state to a JSON file under
/// %ProgramData%\GunWall. State is machine-wide because WFP filters are
/// machine-wide. No data is transmitted anywhere — this is a local file only.
/// </summary>
public sealed class RuleStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true
    };

    private readonly string _dir;
    private readonly string _file;

    /// <summary>Full path of the profile file, for diagnostics. Two builds run
    /// from different folders resolve this differently if either is portable,
    /// and nothing recorded which one was in use.</summary>
    public string FilePath => _file;
    private readonly object _gate = new();

    /// <summary>What a newer version saved and this one does not know (0.99.282). Running an older
    /// version in between switched those settings off. Held here and not in the profile: written
    /// back by <see cref="Save"/> only, so never part of an export, a backup or the diagnostics.</summary>
    private Dictionary<string, JsonElement> _newer = new();

    public RuleStore()
    {
        // WHERE THE PROFILE LIVES, and why it moved in 0.99.104.
        //
        // It used to sit in the application's own folder. That reads as "portable"
        // and behaves as "deleted on every update": publishing a new build over the
        // same directory, or unzipping a new version beside the old one, loses
        // every allow and block decision the user ever made. On a firewall that
        // means every application is asked about again from scratch, and anything
        // that does not prompt is silently denied.
        //
        // So the default is now ProgramData - one machine-wide profile that
        // survives replacing the executable. ProgramData rather than LocalAppData
        // because GunWall always runs elevated and its rules apply to the whole
        // machine, not to whoever happened to launch it.
        //
        // Portable mode is still available and is now DELIBERATE: create a file
        // named "portable.txt" next to GunWall.exe and the profile lives beside it
        // again. Opt-in, because the cost of getting this wrong by accident is the
        // user's entire configuration.
        // ProfilePaths owns this decision; RuleStore only asks. Keeping a second
        // copy here is what let three other call sites drift away from it.
        string legacyDir = Path.Combine(AppContext.BaseDirectory, "GunWallData");
        _dir = ProfilePaths.DataFolder;
        if (!string.Equals(_dir, legacyDir, StringComparison.OrdinalIgnoreCase))
            TryMigrateLegacyProfile(legacyDir, _dir);

        _file = Path.Combine(_dir, "rules.json");
    }

    /// <summary>Copies a profile left beside the executable into the shared
    /// folder, once, if the shared folder has none.
    ///
    /// Guarded on the DESTINATION being empty rather than on a marker file, so it
    /// cannot overwrite a profile the user has since built up - and so a rollback
    /// followed by a re-upgrade does not clobber newer decisions with older ones.</summary>
    private static void TryMigrateLegacyProfile(string legacyDir, string targetDir)
    {
        try
        {
            string legacyRules = Path.Combine(legacyDir, "rules.json");
            string targetRules = Path.Combine(targetDir, "rules.json");
            if (!File.Exists(legacyRules) || File.Exists(targetRules)) return;

            Directory.CreateDirectory(targetDir);
            foreach (string src in Directory.GetFiles(legacyDir))
            {
                string dst = Path.Combine(targetDir, Path.GetFileName(src));
                if (!File.Exists(dst)) File.Copy(src, dst);
            }
            Services.DiagnosticLog.Log(
                $"Profile migrated: found an existing profile at {legacyDir} and copied it to "
                + $"{targetDir}, which survives replacing the executable. The original was left "
                + "in place and is no longer read.");
        }
        catch (Exception ex)
        {
            Services.DiagnosticLog.LogException("TryMigrateLegacyProfile", ex);
        }
    }

    public StoreData Load()
    {
        lock (_gate)
        {
            _newer = new();
            // Whatever stops this must not look like a damaged profile: that starts without rules.
            try { if (_dir == ProfilePaths.DataFolder) DataFolderAccess.ClaimDataFolder(DiagnosticLog.Log); }
            catch (Exception ex) { throw new ProfileInUseException(_file, ex); }
            try
            {
                MigrateFromLegacyLocation();
                if (!File.Exists(_file)) return new StoreData();
                string json = ReadProfileText();
                var data = JsonSerializer.Deserialize<StoreData>(json, ReadOpts) ?? new StoreData();
                _newer = NotKnown(json);
                return data;
            }
            // Not without rules (0.99.273): that turned protection off, and the next save
            // replaced the real profile with an empty one.
            catch (IOException ex) when (ProfileInUseException.Is(ex)) { throw new ProfileInUseException(_file, ex); }
            catch (Exception ex)
            {
                // Starting clean rather than crashing is right. Doing it SILENTLY
                // was not: the next Save() overwrote a file that may have been
                // recoverable, and the only visible symptom was a machine that had
                // forgotten every rule. On 2026-09-08 that presented as a reconcile
                // deleting 316 live filters, and there was no log line anywhere
                // saying the profile had failed to load.
                //
                // Keep the original before anything can overwrite it, and say so.
                string kept = "";
                try
                {
                    if (File.Exists(_file))
                    {
                        kept = _file + $".unreadable-{DateTime.Now:yyyyMMdd-HHmmss}";
                        File.Copy(_file, kept, overwrite: true);
                    }
                }
                catch { /* the log line below still gets written */ }

                DiagnosticLog.Log(
                    $"PROFILE COULD NOT BE READ ({ex.GetType().Name}: {ex.Message}). "
                    + "GunWall has started with default settings and NO rules. "
                    + (kept.Length > 0
                        ? $"The original was kept as {Path.GetFileName(kept)} and has not "
                        + "been modified - rules can be recovered from it."
                        : "The original could not be copied.")
                    + " Protection will be off until this is resolved.");

                return new StoreData();
            }
        }
    }

    private static Dictionary<string, JsonElement> NotKnown(string json)
    {
        var known = ReadOpts.GetTypeInfo(typeof(StoreData)).Properties.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(json);
        var rest = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
            foreach (var p in doc.RootElement.EnumerateObject())
                if (!known.Contains(p.Name)) rest[p.Name] = p.Value.Clone();
        if (rest.Count > 0) DiagnosticLog.Log($"Profile: {rest.Count} setting(s) of a newer version are kept: {string.Join(", ", rest.Keys)}.");
        return rest;
    }

    /// <summary>For Remove all: what a newer version blocked must not come back with it.</summary>
    public void ForgetNewer() { lock (_gate) _newer = new(); }

    /// <summary>Reads the profile. Denied access is a permissions fault, not a
    /// damaged file: the folder's permissions are repaired once and the read
    /// retried, rather than starting with no rules (0.99.200 - 0.99.199's installer
    /// left the profile unreadable).</summary>
    private string ReadProfileText()
    {
        // Held by another program for a moment (a backup, a virus scanner) it is no damaged
        // file: that starts without rules, with protection off (0.99.272).
        for (int attempt = 0; attempt < 50; attempt++)
        {
            try { return ReadShared(_file); }
            catch (IOException) when (File.Exists(_file)) { Thread.Sleep(100); }
            catch (UnauthorizedAccessException) { break; }
        }
        try { return ReadShared(_file); }
        catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows())
        {
            DiagnosticLog.Log("Profile: access denied - repairing the data folder's permissions and retrying.");
            DataFolderAccess.EnsureUsable(_dir, DiagnosticLog.Log);
            return ReadShared(_file);
        }
    }

    /// <summary>Opened letting a writer replace the file meanwhile (0.99.208): the
    /// window reads the profile while the background service saves it, and a
    /// reader that denied DELETE made the service's save fail.</summary>
    private static string ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(fs);
        return r.ReadToEnd();
    }

    /// <summary>A second process's read of the profile (the window using the
    /// service): no migration, no recovery copy, no log line on failure - and
    /// false instead of an empty profile, so the caller keeps what it has.</summary>
    /// <summary>When the profile file last changed, and its size (0.99.221): a
    /// second process re-reads it only when this differs.</summary>
    public (DateTime When, long Size) FileStamp()
    {
        try { var fi = new FileInfo(_file); return fi.Exists ? (fi.LastWriteTimeUtc, fi.Length) : (DateTime.MinValue, -1); }
        catch { return (DateTime.MinValue, -1); }
    }

    public bool TryLoadQuiet(out StoreData data)
    {
        data = new StoreData();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                if (!File.Exists(_file)) return false;
                var d = JsonSerializer.Deserialize<StoreData>(ReadShared(_file), ReadOpts);
                if (d == null) return false;
                data = d;
                return true;
            }
            catch (IOException) { Thread.Sleep(50); }
            catch (Exception) { return false; }
        }
        return false;
    }

    // A prior GunWall profile in ProgramData (previous releases) first, then the original
    // NetGuardPro location.
    private static string[] LegacyProfiles = new[] { "GunWall", "NetGuardPro" }.Select(name => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), name, "rules.json")).ToArray();

    /// <summary>
    /// One-time migration: earlier alphas stored rules under
    /// %ProgramData%\NetGuardPro. If that file exists and ours doesn't yet,
    /// adopt it so users keep their rules across the rename. Only one an administrator
    /// or SYSTEM made (0.99.276): any program may create that folder.
    /// </summary>
    private void MigrateFromLegacyLocation()
    {
        if (File.Exists(_file)) return;
        Directory.CreateDirectory(_dir);

        foreach (var legacy in LegacyProfiles)
        {
            if (legacy.Equals(_file, StringComparison.OrdinalIgnoreCase)) continue;
            if (File.Exists(legacy) && DataFolderAccess.OwnedByAdmins(legacy))
            {
                try { File.Copy(legacy, _file, overwrite: false); } catch { }
                return;
            }
        }
    }

    /// <summary>The folder where the user's profile is stored (shown in Settings).</summary>
    public string ProfileFolder => _dir;

    public void Save(StoreData data)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(_dir);
            string json;
            if (_newer.Count == 0) json = JsonSerializer.Serialize(data, JsonOpts);
            else
            {
                var all = JsonSerializer.SerializeToNode(data, JsonOpts)!.AsObject();
                foreach (var (name, value) in _newer) all[name] = JsonSerializer.SerializeToNode(value);
                json = all.ToJsonString(JsonOpts);
            }
            // Write to a temp file then move, so a crash mid-write can't corrupt state. On
            // the disk before the rename (0.99.272): Windows may write the new name first,
            // and a power cut in between left a file of zeros.
            string tmp = _file + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                fs.Write(System.Text.Encoding.UTF8.GetBytes(json));
                fs.Flush(flushToDisk: true);
            }
            // A rename, not a copy (0.99.208): another process reading the profile
            // sees the whole old file or the whole new one, never half of each. A
            // reader holding it open is waited for briefly.
            for (int attempt = 0; ; attempt++)
            {
                try { File.Move(tmp, _file, overwrite: true); break; }
                catch (IOException) when (attempt < 10) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) when (attempt < 10) { Thread.Sleep(50); }
            }
        }
    }

    /// <summary>Writes the profile (rules + settings) to a chosen file. The networks this PC has
    /// been on stay out (0.99.262): a shared profile would say where its owner goes.</summary>
    public void Export(StoreData data, string filePath)
    {
        var json = JsonSerializer.SerializeToNode(data, JsonOpts)!.AsObject();
        json.Remove(nameof(StoreData.KnownNetworks));
        json.Remove(nameof(StoreData.NetworkFilterIds));
        json.Remove(nameof(StoreData.DeviceAddresses));   // the devices go with it, not where they were seen
        File.WriteAllText(filePath, json.ToJsonString(JsonOpts));
    }

    /// <summary>Reads a profile from a chosen file. Throws on malformed input.
    /// What describes a PC rather than a choice stays behind (0.99.250): the service
    /// deletes the pending installer and sets the saved DNS servers as SYSTEM, so a
    /// file naming either could delete any file or redirect this PC's DNS.</summary>
    public StoreData Import(string filePath) => Parse(File.ReadAllText(filePath));

    /// <summary>The same from the file's text: the preview reads a profile exactly as the import does.</summary>
    public static StoreData Parse(string json)
    {
        StoreData? data;
        try { data = JsonSerializer.Deserialize<StoreData>(json, ReadOpts); }
        catch (JsonException ex) { throw new InvalidDataException("This file is not a GunWall profile, or it is damaged.", ex); }
        if (data == null) throw new InvalidDataException("Profile file is empty or invalid.");
        data.PendingUpdateVersion = "";
        data.PendingUpdatePath = "";
        data.DnsRedirectActive = false;
        data.DnsGamingSession = false;
        data.DnsSavedAdapters = new();
        data.KnownNetworks = new();
        data.NetworkFilterIds = new();
        data.DeviceAddresses = new();
        data.BlockedDevices = data.BlockedDevices.Where(d => DeviceKeeper.ValidMac(d.Mac = FirewallManager.MacKey(d.Mac)))
            .DistinctBy(d => d.Mac).Take(DeviceKeeper.MaxDevices).ToList();
        foreach (var d in data.BlockedDevices) d.Name = DeviceKeeper.CleanName(d.Name);
        return data;
    }

    /// <summary>Reading a profile: a null keeps the default, and null entries in lists
    /// are dropped (0.99.250). A null list was otherwise saved with the profile and
    /// failed every start after it.</summary>
    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                info =>
                {
                    foreach (var p in info.Properties)
                        if (p.Set is { } set)
                            p.Set = (target, value) => { if (value != null) set(target, DropNulls(value)); };
                },
            },
        },
    };

    private static object DropNulls(object value)
    {
        if (value is System.Collections.IDictionary map)
        {
            foreach (var key in map.Keys.Cast<object>().ToList())
                if (map[key] is { } inside) DropNulls(inside); else map.Remove(key);
        }
        else if (value is System.Collections.IList list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == null) list.RemoveAt(i);
        }
        return value;
    }
}

/// <summary>A network this PC has been on (0.99.262). Home only when the user said so.</summary>
public sealed class KnownNetwork
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The id Windows gave it, and the hardware address of its router: both must match.</summary>
    public string WindowsId { get; set; } = "";
    public string Router { get; set; } = "";
    public bool Home { get; set; }
    /// <summary>The notice about a refused network drive was given (0.99.275).</summary>
    public bool DriveTold { get; set; }
    public DateTime SeenUtc { get; set; }
}

/// <summary>Everything GunWall persists between runs.</summary>
public sealed class StoreData
{
    public List<FirewallRule> Rules { get; set; } = new();
    public bool LockdownEngaged { get; set; }
    public List<ulong> LockdownFilterIds { get; set; } = new();

    /// <summary>Executables already seen once — no alert popup for these.</summary>
    public List<string> KnownApps { get; set; } = new();

    /// <summary>Folders whose programs are allowed without asking (0.99.241), full
    /// paths without a trailing separator. A program in one gets an ordinary allow
    /// rule the first time it connects, marked with the folder that made it.</summary>
    public List<string> AllowedFolders { get; set; } = new();

    /// <summary>Whether the new-connection alert popup is enabled.</summary>
    public bool AlertsEnabled { get; set; } = true;

    /// <summary>Strict (whitelist) mode: block everything except allowed apps.</summary>
    public bool StrictMode { get; set; }
    public List<ulong> StrictFilterIds { get; set; } = new();

    /// <summary>Filter IDs of the always-on permit for GunWall's own executable,
    /// so its update/list/VirusTotal traffic isn't blocked by its own block-all.</summary>
    public List<ulong> SelfFilterIds { get; set; } = new();

    /// <summary>User-customised category dot colors (key -> hex). Empty = defaults.</summary>
    public Dictionary<string, string> CategoryColors { get; set; } = new();

    /// <summary>Free-text notes per executable path (key -> note).</summary>
    public Dictionary<string, string> AppNotes { get; set; } = new();

    /// <summary>User's label for a device on the local network, keyed by its MAC
    /// address with separators stripped and uppercased.
    ///
    /// Keyed on MAC rather than IP deliberately. The MAC is the device; the IP is
    /// only where it happens to be today. Keyed on IP, a router handing out a
    /// different lease would move "My homelab" onto whatever took that address -
    /// a note that is wrong is worse than one that is missing, because it is
    /// believed.
    ///
    /// Every row a scan produces has a MAC: the scanner reads the ARP table and
    /// skips entries without one, so there is no case this cannot key.</summary>
    public Dictionary<string, string> DeviceNotes { get; set; } = new();
    /// <summary>UI/behaviour preferences.</summary>
    public bool StartMinimized { get; set; }
    public bool AlwaysOnTop { get; set; }
    public bool HashesEnabled { get; set; } = true;

    /// <summary>
    /// Kernel event-driven detection. ON by default so GunWall detects every
    /// connection (including blocked/ICMP) like a mature firewall. Protected by
    /// a crash-loop guard that auto-disables it if a session ends uncleanly.
    /// </summary>
    public bool ExperimentalEvents { get; set; } = true;

    /// <summary>User-defined address/port/protocol rules.</summary>
    public List<CustomRule> CustomRules { get; set; } = new();

    /// <summary>Blocked IPs (simple address blocklist).</summary>
    public List<string> Blocklist { get; set; } = new();
    public List<ulong> BlocklistFilterIds { get; set; } = new();

    /// <summary>Run GunWall when Windows starts.</summary>
    public bool RunAtStartup { get; set; }

    /// <summary>UI theme: true = dark, false = light.</summary>
    public bool ThemeDark { get; set; } = true;

    /// <summary>Interface font family name. Empty means the embedded default.
    /// A NAME rather than a file: the font is read from the ones installed on
    /// this machine, so nothing about a user's choice is redistributed.</summary>
    public string UiFontFamily { get; set; } = "";

    /// <summary>VirusTotal API key (optional, user-provided).</summary>
    public string VirusTotalApiKey { get; set; } = "";

    /// <summary>System hardening rules: key -> filter IDs (presence = enabled).</summary>
    public Dictionary<string, List<ulong>> SystemRules { get; set; } = new();

    /// <summary>Send firewall events to the Windows Event Log.</summary>
    public bool EventLogEnabled { get; set; }

    /// <summary>Temporary blocks: exe path (lowercase) -> UTC expiry time.</summary>
    public Dictionary<string, DateTime> TempBlocks { get; set; } = new();

    /// <summary>A pause of protection in progress: when it ends (UTC), and whether
    /// protection was on before it (0.99.203). Saved so a restart or a closed
    /// window cannot turn a five-minute pause into protection off for good.</summary>
    public DateTime? SnoozeUntilUtc { get; set; }
    public bool SnoozeRestoresProtection { get; set; }

    /// <summary>Write each packet-log entry to a CSV file in the profile folder.</summary>
    public bool PacketFileLogging { get; set; }

    /// <summary>Precise per-app byte metering via an ETW kernel-network
    /// session (experimental; approximation is the fallback). Off by default.</summary>
    public bool EtwMeterEnabled { get; set; }

    /// <summary>Upload alerts (0.99.261): the limit in MB per hour, 0 while they are off.</summary>
    public int UploadAlertMB { get; set; }

    /// <summary>A notice when a list blocks a site (0.99.267). Off by default.</summary>
    public bool SiteNoticesOn { get; set; }

    /// <summary>Home and public networks (0.99.262): on or off, the networks met so far, and
    /// the filters of the public ones. No number that is not a filter id may be a ulong here.</summary>
    public bool NetworkModesEnabled { get; set; }
    public List<KnownNetwork> KnownNetworks { get; set; } = new();
    public List<ulong> NetworkFilterIds { get; set; } = new();

    /// <summary>Blocked devices (0.99.279), and the addresses this PC saw them with.</summary>
    public List<BlockedDevice> BlockedDevices { get; set; } = new();
    public List<DeviceAddress> DeviceAddresses { get; set; } = new();

    /// <summary>Programs with hours (0.99.263), and the time zone they are kept in while
    /// Protect settings is on; "" otherwise.</summary>
    public List<ProgramHours> ProgramHours { get; set; } = new();
    public string HoursZone { get; set; } = "";

    /// <summary>Apps with the reactive "Block P2P / direct connections" scope
    /// enabled (lower-cased executable paths).</summary>
    public List<string> P2pApps { get; set; } = new();

    /// <summary>§1: per-app ordered access policies, keyed by lower-cased
    /// executable path. An app with no entry has no policy (allow-all).</summary>
    public Dictionary<string, AppAccessPolicy> AccessPolicies { get; set; } = new();

    /// <summary>Play a sound when a notification popup appears.</summary>
    public bool NotificationSound { get; set; }

    /// <summary>Show a tray balloon when a new app is detected.</summary>
    public bool TrayNotifications { get; set; }

    /// <summary>Seconds before a popup auto-decides; 0 = never (stays open).</summary>
    // Default 0 = never auto-decide: the approval prompt waits for the user
    // rather than silently granting access to something they walked away from.
    public int PopupTimeoutSeconds { get; set; }

    /// <summary>On popup timeout: true = allow, false = block.</summary>
    // Default false = deny. If a decision is ever made without the user - a
    // timeout they configured, or the prompt being dismissed - it must be the
    // safe one. A firewall that fails open isn't a firewall.
    public bool PopupDefaultAllow { get; set; }

    /// <summary>Suppress new-app approval popups while a fullscreen app/game is foreground.</summary>
    public bool FullscreenSilent { get; set; }

    /// <summary>Allow Windows' core processes (CoreWindowsProcesses) without a
    /// popup. On by default; off is the strictest zero trust (0.99.195).</summary>
    public bool AutoAllowCoreWindows { get; set; } = true;

    /// <summary>When several apps are waiting, show them in one review window
    /// instead of one popup each (0.99.195).</summary>
    public bool GroupPrompts { get; set; } = true;

    /// <summary>The review window may open (0.99.196): set on a fresh install
    /// (first run completed) and by Remove all; cleared once it has been shown,
    /// or a few minutes after protection is on without a burst. Mahabub: grouping
    /// is for the first burst after a fresh install or reset only - never after an
    /// ordinary upgrade. Defaults to false so an upgraded profile, which lacks the
    /// property, does not arm it.</summary>
    public bool ReviewWindowPending { get; set; }

    /// <summary>Ask for confirmation before clearing the Activity / Packets logs.</summary>
    public bool ConfirmClearLogs { get; set; } = true;

    /// <summary>Always confirm before exiting, even when the firewall is not active.</summary>
    public bool AlwaysConfirmExit { get; set; }

    /// <summary>Cap on in-memory Activity / Packets rows (0 = unlimited).</summary>
    public int MaxLogEntries { get; set; } = 1000;

    /// <summary>Packets CSV file rotation threshold, in megabytes.</summary>
    public int MaxLogFileMB { get; set; } = 5;

    /// <summary>Keep apps with no rule and no active connections in the Apps list.</summary>
    public bool KeepUnusedApps { get; set; } = true;

    /// <summary>Per-app network-scope blocks. Key is "{lowercased exe path}|{scope}"
    /// (scope = local | lan | incoming); value is the installed WFP filter ids.</summary>
    public Dictionary<string, List<ulong>> ScopeFilters { get; set; } = new();

    /// <summary>Automatically save a timestamped backup of the profile on changes.</summary>
    public bool AutoBackup { get; set; }

    /// <summary>Curated blocklist categories that are on: key -> filter IDs. (Legacy v0.24, migrated on load.)</summary>
    public Dictionary<string, List<ulong>> Blocklists { get; set; } = new();

    /// <summary>Curated blocklist category keys that are enabled (hosts-file based).</summary>
    public List<string> EnabledBlocklists { get; set; } = new();

    /// <summary>Categories enforced via WFP IP filters instead of the hosts file
    /// (used automatically when security software blocks the hosts write):
    /// key -> filter IDs.</summary>
    public Dictionary<string, List<ulong>> BlocklistWfpFilters { get; set; } = new();

    /// <summary>Domains the user unticked in a category's list (Security - Show
    /// domains): category key -> names kept working while the category is on.
    /// Kept across list updates and a settings reset, like the categories.</summary>
    public Dictionary<string, List<string>> BlocklistExclusions { get; set; } = new();

    /// <summary>Selected filtering-DNS provider key ("auto" = network default).</summary>
    public string DnsProvider { get; set; } = "auto";

    // §5 filter-list engine: a user-pointed local domain list (one domain per line,
    // or hosts-style "0.0.0.0 domain"); GunWall watches + folds it into the block.
    public string CustomBlocklistPath { get; set; } = "";
    /// <summary>When the window last sent the list's domains (0.99.215). The service
    /// keeps its own copy (custom-blocklist.txt) and never opens the chosen file;
    /// the window re-sends when that file is newer than this.</summary>
    public DateTime? CustomBlocklistImportedUtc { get; set; }

    // §1 entity rule engine: GeoIP-keyed block rules (country / continent / ASN),
    // matched reactively per connection. EntityReactiveFilters holds the WFP filter
    // IDs of the per-app remote-IP blocks they spawned this session, so they can be
    // torn down deterministically (cleared on startup for a clean slate).
    public List<EntityRule> EntityRules { get; set; } = new();
    public List<ulong> EntityReactiveFilters { get; set; } = new();

    // GeoIP data source: "local" downloads the IPv4 table into GunWall; "api" queries
    // a self-hosted iptoasn-webservice (no download, always fresh, resolves IPv6).
    // Default "local" preserves existing behaviour for upgrades.
    public string GeoIpMode { get; set; } = "local";
    public string GeoIpApiUrl { get; set; } = "";

    // §3 local DNS resolver: GunWall's OWN resolver, bound to 127.0.0.1. Logs every
    // lookup, blocks the listed domains, caches by TTL. It never changes the system
    // DNS by itself (a guided redirect / "Gaming Session" toggle is the next phase),
    // so these are just its saved settings — it only runs when the user starts it.
    // §VT automatic reputation checks: cached VirusTotal verdicts keyed by SHA-256,
    // so each unique file is looked up once and results survive restarts.
    public Dictionary<string, VtCacheEntry> VtCache { get; set; } = new();

    // §10 rule profiles: named snapshots of per-app allow/block rules
    // (profile name -> exePath -> "Status|DisplayName").
    public Dictionary<string, Dictionary<string, string>> RuleProfiles { get; set; } = new();
    public string ActiveProfile { get; set; } = "";

    public int DnsResolverPort { get; set; } = 53;
    public string DnsResolverUpstream { get; set; } = "1.1.1.1";

    /// <summary>§3a: DoH endpoint for the resolver ("" = plaintext UDP).</summary>
    public string DnsDohUrl { get; set; } = "";

    /// <summary>§3a: permit plaintext fallback when DoH fails (default: fail closed).</summary>
    public bool DnsDohFallback { get; set; }

    /// <summary>§3b: check CNAME chains against the blocklist (default: on).</summary>
    public bool DnsBlockCloakedCnames { get; set; } = true;

    /// <summary>Watch the Windows DNS client so domain rules and direct-connection
    /// detection have data without redirecting this PC's DNS (default: on).</summary>
    public bool DnsObserveSystemLookups { get; set; } = true;

    /// <summary>Blocked Windows services, by service name, with the filter ids
    /// each one installed. Keyed by name so a rule survives the service moving
    /// between host processes.</summary>
    public Dictionary<string, List<ulong>> BlockedServices { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Periodically confirm GunWall's filters are still in the kernel,
    /// and re-apply them if something removed them (default: on).</summary>
    public bool TamperWatchEnabled { get; set; } = true;

    /// <summary>Protect settings (stage 4c, 0.99.229): changes from the window that
    /// loosen protection need an administrator unlock. Off by default: the window
    /// already can only be the installed GunWall at the console.</summary>
    public bool ProtectSettings { get; set; }
    /// <summary>The version that last ran with this profile - an upgrade is a change of it.</summary>
    public string LastRunVersion { get; set; } = "";

    /// <summary>Alerts-page categories the user has silenced
    /// (security / protection / network / rules).</summary>
    public List<string> MutedAlertCategories { get; set; } = new();

    /// <summary>Restore GunWall on a single left-click of the tray icon
    /// (double-click always works).</summary>
    public bool TraySingleClick { get; set; }

    /// <summary>UI zoom percentage (100 = normal size).</summary>
    /// <summary>Interface scale. 90 by default: the design's metrics were drawn
    /// for a denser grid than WPF's defaults produce, and at 100 the whole thing
    /// reads a size too large. Existing installs keep whatever they saved.</summary>
    public int UiZoomPercent { get; set; } = 90;

    /// <summary>Application icon size in the Applications list, in pixels:
    /// 16 small, 22 medium (the size it has always been), 32 large.</summary>
    public int AppIconSize { get; set; } = 22;
    public List<string> DnsResolverBlocklist { get; set; } = new();

    // §3 Phase 2: system-DNS routing state. DnsRedirectActive is the user's saved
    // intent (re-applied on launch); DnsGamingSession bypasses the redirect without
    // losing it; DnsSavedAdapters is what to put back (captured before we touch DNS).
    public bool DnsRedirectActive { get; set; }
    public bool DnsGamingSession { get; set; }
    public List<SavedAdapterDns> DnsSavedAdapters { get; set; } = new();

    // ---- Additional data: GeoIP and MAC vendor databases -------------------
    //
    // OFF by default, and deliberately so. A firewall that reaches the network on
    // a schedule nobody asked for is the behaviour GunWall exists to make
    // visible; it does not get an exemption for its own traffic.
    public bool DbAutoRefresh { get; set; }

    /// <summary>Hours between refresh attempts. 6, 12 or 24; anything else is
    /// clamped when read, so a hand-edited profile cannot produce a busy loop.</summary>
    public int DbRefreshHours { get; set; } = 24;

    /// <summary>Last SUCCESSFUL refresh, UTC round-trip format. Empty means never.</summary>
    public string GeoIpLastRefreshUtc { get; set; } = "";
    public string OuiLastRefreshUtc { get; set; } = "";

    /// <summary>Outcome of the last ATTEMPT, successful or not.
    ///
    /// Kept separately from the timestamp because a refresh failing every night
    /// for a month has to be visible. If only successes were recorded the reader
    /// would see an old date with nothing explaining it.</summary>
    public string GeoIpLastRefreshResult { get; set; } = "";
    public string OuiLastRefreshResult { get; set; } = "";

    // ---- Update checking ---------------------------------------------------
    //
    // OFF by default, for the same reason the database refresh is: GunWall does
    // not reach the network on a schedule nobody asked for, and its own traffic
    // gets no exemption from that. An unsigned tool that cannot announce its own
    // fixes is a real cost, and it is the user's to accept rather than ours to
    // assume.
    public bool AutoUpdateCheck { get; set; }

    /// <summary>Days between checks: 1, 7 or 30. Clamped when read, so a
    /// hand-edited profile cannot produce a busy loop against GitHub.</summary>
    public int UpdateCheckDays { get; set; } = 7;

    /// <summary>Fetch the installer as soon as a release is found, so pressing
    /// Update now does not then wait on a download. NEVER installs anything -
    /// that is always a deliberate press.</summary>
    public bool AutoUpdateDownload { get; set; }

    /// <summary>Last ATTEMPTED check, UTC round-trip. Empty means never.</summary>
    public string LastUpdateCheckUtc { get; set; } = "";

    /// <summary>Outcome of the last attempt, successful or not - a check failing
    /// every week for a month has to be visible, and a timestamp alone hides
    /// that.</summary>
    public string LastUpdateCheckResult { get; set; } = "";

    /// <summary>Version found waiting, empty when none. Kept apart from the file
    /// below so "an update exists" survives the download being cleaned up.</summary>
    public string PendingUpdateVersion { get; set; } = "";

    /// <summary>Full path of a downloaded, verified installer, empty when none.
    ///
    /// Its hash is checked AGAIN immediately before it is run. A file that sat on
    /// disk for a week is not the file that was verified a week ago, and this one
    /// is executed elevated.</summary>
    public string PendingUpdatePath { get; set; } = "";

    /// <summary>Set the first time GunWall completes a launch, and by the
    /// installer when it detects an upgrade.
    ///
    /// This is what stops the first-run download offer appearing after every
    /// update. It is written DELIBERATELY rather than inferred from whether a
    /// profile or a database happens to exist: an empty profile is what a fresh
    /// install produces AND what a failed uninstall leaves behind, so the presence
    /// of a file cannot tell the two apart.</summary>
    public bool FirstRunCompleted { get; set; }
}

/// <summary>One adapter's pre-redirect IPv4 DNS setting, so it can be restored
/// exactly: DHCP-assigned, or its original static server list.</summary>
public sealed class SavedAdapterDns
{
    public string Name { get; set; } = "";
    public bool WasDhcp { get; set; }
    public List<string> Servers { get; set; } = new();
}

/// <summary>One cached VirusTotal verdict for a file hash. Found=false means the
/// hash is unknown to VirusTotal (also cached, so we don't ask again).</summary>
public sealed class VtCacheEntry
{
    public bool Found { get; set; }
    public int Flagged { get; set; }
    public int Total { get; set; }
    public DateTime CheckedUtc { get; set; }
}
