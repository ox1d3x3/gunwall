using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>
/// Resolves PIDs to process names and executable paths.
///
/// Path resolution uses QueryFullProcessImageName with PROCESS_QUERY_LIMITED_
/// INFORMATION rather than Process.MainModule. MainModule throws Access Denied
/// for any process at higher integrity or owned by another user (services
/// running as SYSTEM, security software, VPN helpers, etc.), which would cause
/// those apps to silently vanish from detection. The limited-information query
/// succeeds for the large majority of processes, so far more apps are seen.
///
/// Results are cached per PID (path resolution is the most expensive call), and
/// dead PIDs are evicted each snapshot so recycled IDs never show stale names.
/// </summary>
public sealed class ProcessService
{
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(
        IntPtr hProcess, uint flags, StringBuilder buffer, ref uint size);

    // EnumProcesses (psapi.h), under the name Kernel32 exports it by since Windows 7.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool K32EnumProcesses([Out] uint[] processIds, uint cb, out uint bytesReturned);

    /// <summary>The ids of all processes. Nothing says the buffer was too small, so a
    /// full one is tried again at twice the size, as the documentation advises.</summary>
    private static int[] LiveProcessIds()
    {
        for (var ids = new uint[1024]; ; ids = new uint[ids.Length * 2])
        {
            uint size = (uint)ids.Length * sizeof(uint);
            if (!K32EnumProcesses(ids, size, out uint bytes)) throw new System.ComponentModel.Win32Exception();
            if (bytes < size) return Array.ConvertAll(ids[..(int)(bytes / sizeof(uint))], id => (int)id);
        }
    }

    private readonly Dictionary<int, (string Name, string Path)> _cache = new();
    private readonly object _gate = new();

    /// <summary>Terminates a process by PID. Returns false if it can't be ended.</summary>
    public static bool KillProcess(int pid)
    {
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            p.Kill();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public Dictionary<int, (string Name, string Path)> SnapshotProcesses()
    {
        // Called concurrently by the sampling loop and the (faster) detection loop.
        // Dictionary is not thread-safe: unsynchronized concurrent writes corrupt its
        // internal buckets and throw IndexOutOfRangeException from deep inside - the
        // exact failure the diagnostics captured. One lock serializes the two loops.
        lock (_gate)
        {
            // Perf: both loops land here up to ~5x/sec, but a process table can't
            // meaningfully change in a quarter second. Reuse the last enumeration
            // within 250ms.
            // Callers still get their own copy, so nothing shared can be mutated.
            if ((DateTime.UtcNow - _lastEnumUtc).TotalMilliseconds < 250)
                return new Dictionary<int, (string, string)>(_cache);

            // Ids only (0.99.246), and details for the few that are new:
            // Process.GetProcesses() made an object per process, 591 KB on every poll.
            var live = new HashSet<int>(LiveProcessIds());
            Dictionary<int, string>? hidden = null;
            foreach (int pid in live)
                if (!_cache.ContainsKey(pid))
                {
                    string path = ResolvePath(pid);
                    // A protected process shows no path, and asking for its name makes Windows list
                    // every process: listed once for all of them, not 88 times (0.99.270).
                    string? name = path.Length > 0 ? null : (hidden ??= AllNames()).GetValueOrDefault(pid);
                    _cache[pid] = (ShownName.Safe(name ?? SafeProcessName(pid, path)), path);
                }

            var dead = _cache.Keys.Where(pid => !live.Contains(pid)).ToList();
            foreach (var pid in dead) _cache.Remove(pid);

            _lastEnumUtc = DateTime.UtcNow;
            return new Dictionary<int, (string, string)>(_cache);
        }
    }

    private DateTime _lastEnumUtc = DateTime.MinValue;

    /// <summary>
    /// Robust path resolution. Tries the limited-information query first (works
    /// for most processes), then falls back to MainModule for the rest.
    /// </summary>
    private static string ResolvePath(int pid)
    {
        if (pid <= 0) return "";
        IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageNameW(h, 0, sb, ref size))
                    return sb.ToString(0, (int)size);
            }
            finally { CloseHandle(h); }
        }

        // Fallback for the few cases the query can't open.
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.MainModule?.FileName ?? "";
        }
        catch { return ""; }
    }

    public List<AppInfo> GetNetworkedApps(IEnumerable<ConnectionInfo> connections,
                                          Dictionary<int, (string Name, string Path)> processes)
    {
        using var _perf = PerfMonitor.Measure("ProcessService.GetNetworkedApps");   // a cold-boot suspect (0.99.161 bundle)
        var byPath = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in connections)
        {
            if (!processes.TryGetValue(c.ProcessId, out var proc)) continue;
            if (string.IsNullOrEmpty(proc.Path)) continue;
            if (!byPath.TryGetValue(proc.Path, out var app))
            {
                app = new AppInfo { Name = proc.Name, ExecutablePath = proc.Path };
                byPath[proc.Path] = app;
            }
            app.ActiveConnections++;
        }
        return Sort(byPath.Values);
    }

    public List<AppInfo> GetAllApps(IEnumerable<ConnectionInfo> connections,
                                    Dictionary<int, (string Name, string Path)> processes)
    {
        using var _perf = PerfMonitor.Measure("ProcessService.GetAllApps");   // a cold-boot suspect (0.99.161 bundle)
        var counts = new Dictionary<int, int>();
        foreach (var c in connections)
            counts[c.ProcessId] = counts.TryGetValue(c.ProcessId, out var n) ? n + 1 : 1;

        var byPath = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pid, proc) in processes)
        {
            if (string.IsNullOrEmpty(proc.Path)) continue;
            if (!byPath.TryGetValue(proc.Path, out var app))
            {
                app = new AppInfo { Name = proc.Name, ExecutablePath = proc.Path };
                byPath[proc.Path] = app;
            }
            if (counts.TryGetValue(pid, out var n)) app.ActiveConnections += n;
        }
        return Sort(byPath.Values);
    }

    private static List<AppInfo> Sort(IEnumerable<AppInfo> apps) =>
        apps.OrderByDescending(a => a.ActiveConnections)
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Whether the program at this path runs, as far as <paramref name="procs"/> can say
    /// (0.99.283). What cannot be told counts as running: Windows hides the path of a protected
    /// program, and one on a network drive can show another path than its connection did. Those
    /// are compared by name.</summary>
    public static bool MayBeRunning(IReadOnlyDictionary<int, (string Name, string Path)> procs, string exePath)
    {
        if (!exePath.Contains('\\')) return true;   // Windows itself, not a file
        string file = System.IO.Path.GetFileName(exePath);
        string name = ShownName.Safe(file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file);
        foreach (var (pid, p) in procs)
        {
            bool same = p.Path.Length == 0
                ? p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || p.Name == $"PID {pid}"
                : p.Path.Equals(exePath, StringComparison.OrdinalIgnoreCase)
                  || (!OnDrive(p.Path) || !OnDrive(exePath)) && System.IO.Path.GetFileName(p.Path).Equals(file, StringComparison.OrdinalIgnoreCase);
            if (same && StillRuns(pid)) return true;
        }
        return false;
    }

    /// <summary>False for a program that has ended while another still holds it open:
    /// Windows goes on listing it.</summary>
    private static bool StillRuns(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return true; }
        catch (ArgumentException) { return false; }
        catch { return true; }
    }

    private static bool OnDrive(string path) => path.Length > 2 && path[1] == ':';

    /// <summary>The file is not there any more (0.99.283). False when that cannot be told: a
    /// network path, or a folder this account may not look into - File.Exists says no to both.</summary>
    public static bool FileGone(string exePath)
    {
        if (!OnDrive(exePath)) return false;
        try { System.IO.File.GetAttributes(exePath); return false; }
        catch (Exception ex) { return ex is System.IO.FileNotFoundException or System.IO.DirectoryNotFoundException; }
    }

    private static Dictionary<int, string> AllNames()
    {
        var names = new Dictionary<int, string>();
        try
        {
            foreach (var p in Process.GetProcesses())
                using (p) names[p.Id] = p.ProcessName;
        }
        catch { /* asked one by one instead */ }
        return names;
    }

    private static string SafeProcessName(int pid, string path)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName; }
        // A process that has ended but is still held open has a path and no name (0.99.248).
        catch { return path.Length > 0 ? System.IO.Path.GetFileNameWithoutExtension(path) : $"PID {pid}"; }
    }
}
