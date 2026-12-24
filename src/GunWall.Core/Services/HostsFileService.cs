using System.Diagnostics;
using System.IO;

namespace GunWall.Services;

/// <summary>
/// Manages a clearly-delimited GunWall section inside the Windows hosts file
/// (C:\Windows\System32\drivers\etc\hosts). Domain-based blocking: each blocked
/// domain becomes a "0.0.0.0 domain" sink line, which is instant to apply and
/// robust to the server changing IP. Everything outside the GunWall markers is
/// preserved untouched, and the original hosts file is backed up once.
/// </summary>
public static class HostsFileService
{
    private const string BeginMarker = "# >>> GunWall managed block BEGIN (auto-generated - do not edit inside) >>>";
    private const string EndMarker = "# <<< GunWall managed block END <<<";

    public static string HostsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    /// <summary>Why the last write did not hold, "" when it did (0.99.237).</summary>
    public static string LastFailure { get; private set; } = "";

    private static string BackupPath(string dataFolder) => Path.Combine(dataFolder, "hosts.backup");

    /// <summary>Domains currently in the GunWall block.</summary>
    public static List<string> GetBlockedDomains()
    {
        var domains = new List<string>();
        try
        {
            if (!File.Exists(HostsPath)) return domains;
            bool inBlock = false;
            foreach (var raw in File.ReadAllLines(HostsPath))
            {
                var line = raw.Trim();
                if (line.Equals(BeginMarker, StringComparison.OrdinalIgnoreCase)) { inBlock = true; continue; }
                if (line.Equals(EndMarker, StringComparison.OrdinalIgnoreCase)) { inBlock = false; continue; }
                if (inBlock && line.StartsWith("0.0.0.0 ", StringComparison.Ordinal))
                    domains.Add(line.Substring(8).Trim());
            }
        }
        catch { }
        return domains;
    }

    /// <summary>
    /// Replaces the GunWall block with sink entries for the given domains.
    /// An empty set removes the block entirely. Returns true on success.
    /// </summary>
    public static bool SetBlockedDomains(IEnumerable<string> domains, string dataFolder)
    {
        var sorted = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in domains)
        {
            var dd = (d ?? "").Trim();
            if (dd.Length > 0) sorted.Add(dd);
        }

        // No-op if the file already matches the desired state. Needless writes to
        // the hosts file are treated as suspicious by behavioural AV engines, so
        // we only ever write when the content genuinely changes.
        try
        {
            var current = new SortedSet<string>(GetBlockedDomains(), StringComparer.OrdinalIgnoreCase);
            if (current.SetEquals(sorted)) return true;
        }
        catch { }

        // One-time backup of the user's original hosts file.
        try
        {
            string backup = BackupPath(dataFolder);
            if (!File.Exists(backup) && File.Exists(HostsPath))
                File.Copy(HostsPath, backup);
        }
        catch { }

        // A single write, then read back to confirm it stuck. We deliberately do
        // NOT hammer the file with retries: when security software reverts the
        // hosts file it does so persistently, and repeated rapid writes only make
        // the process look more like a hosts-hijacker. If the write doesn't stick,
        // the caller falls back to WFP firewall rules for small lists.
        try
        {
            string existing = File.Exists(HostsPath) ? File.ReadAllText(HostsPath) : "";
            string userContent = StripBlock(existing);

            var sb = new System.Text.StringBuilder();
            sb.Append(userContent.TrimEnd('\r', '\n'));
            if (sorted.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine();
                sb.AppendLine(BeginMarker);
                sb.AppendLine($"# {sorted.Count} domains blocked by GunWall. Manage these from the app, not by hand.");
                foreach (var d in sorted) sb.Append("0.0.0.0 ").AppendLine(d);
                sb.AppendLine(EndMarker);
            }
            sb.AppendLine();

            // A read-only hosts file refuses every writer, SYSTEM included, with the
            // same "access denied" a security product gives (0.99.238). The attribute
            // is lifted for the write and put back, so whoever set it finds it set.
            bool wasReadOnly = false;
            try
            {
                var attrs = File.Exists(HostsPath) ? File.GetAttributes(HostsPath) : FileAttributes.Normal;
                wasReadOnly = (attrs & FileAttributes.ReadOnly) != 0;
                if (wasReadOnly) File.SetAttributes(HostsPath, attrs & ~FileAttributes.ReadOnly);
            }
            catch { }
            try { File.WriteAllText(HostsPath, sb.ToString()); }
            finally
            {
                if (wasReadOnly)
                    try { File.SetAttributes(HostsPath, File.GetAttributes(HostsPath) | FileAttributes.ReadOnly); } catch { }
            }

            int onDisk = GetBlockedDomains().Count;
            if (sorted.Count == 0 ? onDisk == 0 : onDisk > 0)
            {
                FlushDns();
                LastFailure = "";
                return true;
            }
            LastFailure = "the file was written, but GunWall's lines were gone when it was read back - something restored it";
        }
        catch (Exception ex)
        {
            // Which of the two it is decides what to tell the user (0.99.237):
            // access denied is a lock, a vanished write is a restore.
            string ro = "";
            try { ro = (File.GetAttributes(HostsPath) & FileAttributes.ReadOnly) != 0 ? " (the file is marked read-only)" : " (the file is not read-only, so something is protecting it)"; } catch { }
            LastFailure = ex is UnauthorizedAccessException
                ? "Windows denied access to the hosts file" + ro
                : $"{ex.GetType().Name}: {ex.Message}";
        }

        return false;
    }

    private static string StripBlock(string content)
    {
        if (string.IsNullOrEmpty(content)) return "";
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var kept = new List<string>();
        bool inBlock = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Equals(BeginMarker, StringComparison.OrdinalIgnoreCase)) { inBlock = true; continue; }
            if (line.Equals(EndMarker, StringComparison.OrdinalIgnoreCase)) { inBlock = false; continue; }
            if (!inBlock) kept.Add(raw);
        }
        return string.Join(Environment.NewLine, kept);
    }

    /// <summary>Flushes the DNS resolver cache so hosts changes take effect at once.</summary>
    public static void FlushDns()
    {
        try
        {
            var psi = new ProcessStartInfo(ShellHelper.System32("ipconfig.exe"), "/flushdns")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(5000);
        }
        catch { }
    }
}
