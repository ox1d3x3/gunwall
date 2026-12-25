using System.Globalization;
using System.IO;
using System.Text;

namespace GunWall.Services;

/// <summary>
/// Upload alerts (0.99.261): says so once when a program sends far more to the internet
/// than it normally does - more than the chosen limit within 60 minutes, and more than
/// three times its busiest hour of the last 30 days. Quiet for the first seven days, while
/// nothing is known about any program.
///
/// Normal is one number per program and day, in the private "history" folder. An hour
/// becomes part of it once it is over, so the hour being judged is not its own normal.
///
/// Engine thread only; the file is written on a pool thread.
/// </summary>
public sealed class UploadWatch
{
    public const string FileName = "uploads.txt";
    public const int HourMinutes = 60, KeepDays = 30, LearnDays = 7, TimesNormal = 3;
    private const long WorthKeeping = 1024 * 1024;   // smaller hours cannot matter: the lowest limit is 100 MB
    private const int SaveEveryMinutes = 5;

    private sealed class Sender
    {
        /// <summary>Bytes per minute: the last hour, which is judged, and the one before it.</summary>
        public readonly long[] Minutes = new long[2 * HourMinutes];
        /// <summary>The busiest hour that ended on each day.</summary>
        public readonly Dictionary<DateTime, long> Peaks = new();
        public DateTime ToldUtc = DateTime.UnixEpoch;
    }

    private readonly string _dir;
    private readonly Action<string> _lockFolder;
    private readonly Dictionary<string, Sender> _senders = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<int, (string Name, string Path)> _before = new();
    private int _slot;
    private long _minute = -1, _triedMinute = -1, _savedMinute, _unplaced;
    private DateTime _sinceUtc;
    private bool _loaded, _forgotten;

    private readonly object _disk = new();
    private string? _text;               // waiting to be written
    private bool _folderReady;           // under _disk
    private volatile bool _dirty;
    private volatile string _problem = "";

    public UploadWatch(string profileFolder, Action<string>? lockFolder = null)
    {
        _dir = Path.Combine(profileFolder, ConnectionHistory.FolderName);
        _lockFolder = lockFolder ?? DataFolderAccess.LockPrivate;
    }

    private string FilePath => Path.Combine(_dir, FileName);
    private DateTime LearnedUtc => _sinceUtc.AddDays(LearnDays);

    /// <summary>One line for Settings.</summary>
    public string State(DateTime utc) =>
        _problem.Length > 0 ? _problem
        : !_loaded ? ""
        : utc < LearnedUtc ? $"Learning what is normal until {LearnedUtc.ToLocalTime().ToString("d MMMM", CultureInfo.InvariantCulture)}."
        : "Watching.";

    /// <summary>Numbers only, for the diagnostics export.</summary>
    public string Report(DateTime utc) =>
        $"{State(utc)} {_senders.Count} program(s) known, {AppUsageService.FormatBytes(_unplaced)} from programs that had already closed.";

    /// <summary>Once a second.</summary>
    /// <param name="limitMb">The limit; 0 while the alerts are off, which deletes what was learned.</param>
    /// <param name="sent">Bytes sent to the internet since the last call, by process id.</param>
    /// <param name="nowMs">A clock that only moves forward: a time sync cannot stretch the hour.</param>
    public List<UpkeepNotice> Tick(int limitMb, Dictionary<uint, long> sent,
                                   Dictionary<int, (string Name, string Path)> procs, long nowMs, DateTime utc)
    {
        var notices = new List<UpkeepNotice>();
        long minute = nowMs / 60_000;
        if (limitMb <= 0)
        {
            if (!_forgotten && minute != _triedMinute) { _triedMinute = minute; _forgotten = Forget(); }
            return notices;
        }
        _forgotten = false;
        if (!_loaded)
        {
            if (minute == _triedMinute) return notices;
            _triedMinute = minute;
            if (!Load(utc)) return notices;
            _minute = _savedMinute = minute;
            _triedMinute = -1;   // off again a moment later deletes at once
        }

        if (minute > _minute)
        {
            for (long n = Math.Min(minute - _minute, 2 * HourMinutes); n > 0; n--) NextMinute(utc);
            _minute = minute;
            DropOld(utc);
        }

        var active = new Dictionary<string, (string Name, string Path)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pid, bytes) in sent)
        {
            // A program that has just closed is still in the list of a second ago.
            if (!procs.TryGetValue((int)pid, out var p) && !_before.TryGetValue((int)pid, out p)) { _unplaced += bytes; continue; }
            string id = Identity(p.Name, p.Path);
            if (id.Length == 0) { _unplaced += bytes; continue; }
            if (!_senders.TryGetValue(id, out var s)) _senders[id] = s = new Sender();
            s.Minutes[_slot] += bytes;
            active[id] = p;
        }
        _before = procs;

        foreach (var (id, p) in active)
        {
            var s = _senders[id];
            long hour = Sum(s, HourMinutes - 1), normal = s.Peaks.Count > 0 ? s.Peaks.Values.Max() : 0;
            if (hour <= limitMb * 1024L * 1024 || hour <= TimesNormal * normal
                || utc < LearnedUtc || utc - s.ToldUtc < TimeSpan.FromDays(1)) continue;
            s.ToldUtc = utc;
            _dirty = true;
            _savedMinute = _minute - SaveEveryMinutes;   // now: a restart must not say it again
            notices.Add(new UpkeepNotice("warn",
                $"{ShownName.Safe(p.Name)} sent {AppUsageService.FormatBytes(hour)} in one hour",
                normal > 0 ? $"Busiest hour in {KeepDays} days: {AppUsageService.FormatBytes(normal)}."
                           : "It has not sent this much before.",
                Program: p.Path.Length > 0 ? p.Path : p.Name, Utc: utc));
        }

        if (_dirty && _minute - _savedMinute >= SaveEveryMinutes) Save(wait: false);
        return notices;
    }

    /// <summary>One program over its updates: the version in the path is left out, as rules
    /// do (<see cref="VersionedPaths"/>). Anything else in another folder is another program.</summary>
    internal static string Identity(string name, string path)
    {
        if (path.Length == 0) return ShownName.Safe(name);   // System, and what may not be opened
        if (VersionedPaths.Split(path) is { } v) path = $@"{v.Parent}\{v.Prefix}*\{v.Rest}";
        else
        {
            // ...\WindowsApps\Name_Version_Arch_Resource_Publisher\...
            var parts = path.Split('\\');
            int i = Array.FindIndex(parts, x => x.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase)) + 1;
            if (i > 0 && i < parts.Length && parts[i].Split('_') is { Length: 5 } package)
            {
                package[1] = "*";
                parts[i] = string.Join('_', package);
                path = string.Join('\\', parts);
            }
        }
        return ShownName.Safe(path);
    }

    /// <summary>The 60 minutes that began <paramref name="oldest"/> minutes ago.</summary>
    private long Sum(Sender s, int oldest)
    {
        long sum = 0;
        for (int age = oldest; age > oldest - HourMinutes; age--)
            sum += s.Minutes[(_slot - age + 2 * HourMinutes) % (2 * HourMinutes)];
        return sum;
    }

    private void NextMinute(DateTime utc)
    {
        _slot = (_slot + 1) % (2 * HourMinutes);
        var day = utc.AddMinutes(-HourMinutes).Date;
        foreach (var s in _senders.Values)
        {
            s.Minutes[_slot] = 0;
            long hour = Sum(s, 2 * HourMinutes - 1);   // over, and no part of the hour being judged
            if (hour < WorthKeeping || (s.Peaks.TryGetValue(day, out long peak) && peak >= hour)) continue;
            s.Peaks[day] = hour;
            _dirty = true;
        }
    }

    private void DropOld(DateTime utc)
    {
        var oldest = utc.Date.AddDays(-KeepDays);
        foreach (var (id, s) in _senders.ToList())
        {
            foreach (var day in s.Peaks.Keys.Where(d => d < oldest).ToList()) { s.Peaks.Remove(day); _dirty = true; }
            if (s.Peaks.Count == 0 && Array.TrueForAll(s.Minutes, b => b == 0)) _senders.Remove(id);
        }
    }

    // ------------------------------------------------------------------ disk
    // "since <unix time>", then per program: identity, last notice, day=bytes,day=bytes

    private bool Load(DateTime utc)
    {
        try
        {
            _senders.Clear();
            _sinceUtc = default;
            if (File.Exists(FilePath))
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var c = line.Split('\t');
                    if (c.Length == 2 && c[0] == "since") _sinceUtc = Time(c[1], utc);
                    if (c.Length != 3 || c[0].Length == 0) continue;   // a damaged line costs one program
                    var s = new Sender { ToldUtc = Time(c[1], utc) };
                    foreach (var part in c[2].Split(','))
                        if (part.Split('=') is { Length: 2 } p && long.TryParse(p[1], out long bytes) && bytes > 0
                            && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                            s.Peaks[day] = bytes;
                    _senders[c[0]] = s;
                }
            if (_sinceUtc == default) { _sinceUtc = utc; _dirty = true; Save(wait: false); }
            _problem = "";
            return _loaded = true;
        }
        catch (Exception ex) { Problem("What programs normally send could not be read", ex); return false; }
    }

    /// <summary>Never in the future: a clock that was wrong would keep the alerts quiet.</summary>
    private static DateTime Time(string unix, DateTime utc) =>
        long.TryParse(unix, out long s) && s >= 0 && s <= (long)(utc - DateTime.UnixEpoch).TotalSeconds ? DateTime.UnixEpoch.AddSeconds(s) : utc;

    private void Save(bool wait)
    {
        static long Unix(DateTime t) => (long)(t - DateTime.UnixEpoch).TotalSeconds;
        var text = new StringBuilder($"since\t{Unix(_sinceUtc)}\n");
        foreach (var (id, s) in _senders)
            if (s.Peaks.Count > 0 || s.ToldUtc > DateTime.UnixEpoch)
                text.Append(id).Append('\t').Append(Unix(s.ToldUtc)).Append('\t')
                    .AppendJoin(',', s.Peaks.Select(p => p.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "=" + p.Value)).Append('\n');
        _dirty = false;
        _savedMinute = _minute;
        Interlocked.Exchange(ref _text, text.ToString());
        if (wait) Write(); else Task.Run(Write);
    }

    private void Write()
    {
        lock (_disk)
        {
            if (Interlocked.Exchange(ref _text, null) is not { } text) return;   // a later save took it along
            try
            {
                if (!_folderReady)
                {
                    Directory.CreateDirectory(_dir);
                    _lockFolder(_dir);   // before the first line, never after
                    _folderReady = true;
                }
                File.WriteAllText(FilePath + ".tmp", text);
                File.Move(FilePath + ".tmp", FilePath, overwrite: true);
                _problem = "";
            }
            catch (Exception ex) { _dirty = true; Problem("What programs normally send could not be saved", ex); }
        }
    }

    private void Problem(string what, Exception ex)
    {
        string text = $"{what} ({ex.Message}).";
        if (text != _problem) DiagnosticLog.Log("Upload alerts: " + text);
        _problem = text;
    }

    /// <summary>Deletes what was learned. While the alerts are on, learning starts again.</summary>
    public bool Forget()
    {
        _senders.Clear();
        _loaded = _dirty = false;
        _triedMinute = -1;
        lock (_disk)
            try
            {
                _text = null;
                if (File.Exists(FilePath)) File.Delete(FilePath);
                _problem = "";
                return true;
            }
            catch (Exception ex) { Problem("What programs normally send could not be deleted", ex); return false; }
    }

    /// <summary>The last write. The hour under way counts as over.</summary>
    public void Close(DateTime utc)
    {
        if (!_loaded) return;
        for (int i = 0; i < HourMinutes; i++) NextMinute(utc);
        Save(wait: true);
        _loaded = false;
    }
}
