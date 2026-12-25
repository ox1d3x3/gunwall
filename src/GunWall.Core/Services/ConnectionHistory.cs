using System.Globalization;
using System.IO;
using System.Text;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>What the History page asks for.</summary>
/// <param name="Text">Matches program, site, address, country and network; "" for all.</param>
/// <param name="FromUtc">Rows last seen before this are left out.</param>
/// <param name="Blocked">Only blocked (true) or allowed (false) rows; null for both.</param>
public sealed record HistoryQuery(string Text, DateTime FromUtc, bool? Blocked);

/// <summary>One program and one site (or address), over the whole range asked for. The
/// fields that differ from connection to connection are those of the latest one.</summary>
public sealed class HistoryHit
{
    public string App { get; set; } = "";
    public string Path { get; set; } = "";
    public string Site { get; set; } = "";
    /// <summary>The latest first; at most <see cref="ConnectionHistory.MaxAddresses"/>.</summary>
    public List<string> Addresses { get; set; } = new(1);
    public string Country { get; set; } = "";
    public string Network { get; set; } = "";
    public string Protocol { get; set; } = "";
    public string Direction { get; set; } = "";
    public int Port { get; set; }
    public bool Blocked { get; set; }
    public string Reason { get; set; } = "";
    public long Count { get; set; }
    public DateTime FirstUtc { get; set; }
    public DateTime LastUtc { get; set; }
}

public sealed class HistoryResult
{
    public List<HistoryHit> Rows { get; set; } = new();
    /// <summary>How many there are; <see cref="Rows"/> holds the latest 500.</summary>
    public int Total { get; set; }
    /// <summary>A newer search took its place; there is nothing to show.</summary>
    public bool Replaced { get; set; }
    public int DaysStored { get; set; }
    public long Bytes { get; set; }
    /// <summary>Connections not recorded since the start: a limit was reached or a write failed.</summary>
    public long LeftOut { get; set; }
    /// <summary>Why nothing is being recorded, or "".</summary>
    public string Problem { get; set; } = "";
}

/// <summary>
/// The connection history (0.99.258): which program reached which address, kept for days.
/// One text file per UTC day in the data folder's "history" folder, which only SYSTEM and
/// administrators can open. Off until the user starts it.
///
/// <see cref="Record"/> runs on the engine thread and only adds to a table in memory.
/// Everything that touches the disk runs elsewhere, one thing at a time (_disk).
/// The settings live in that folder too and not in the profile: they belong to this PC, so
/// an imported profile or a restored backup never switches recording on.
/// </summary>
public sealed class ConnectionHistory : IDisposable
{
    public const string FolderName = "history";
    public const int MaxHits = 500, MaxAddresses = 8;
    public static readonly int[] DayChoices = { 7, 30, 90 };

    // Limits, settable for the bench.
    internal int MaxRowsInMemory = 20_000;
    internal long MaxDayBytes = 25L * 1024 * 1024, MaxTotalBytes = 100L * 1024 * 1024;
    private static readonly TimeSpan WriteEvery = TimeSpan.FromMinutes(5);

    private readonly record struct Key(string Path, string Address, string Site, int Port,
                                       string Protocol, string Direction, bool Blocked);

    private sealed class Row
    {
        public DateTime First, Last;
        public long Count;
        public string Country = "", Network = "", Reason = "";
    }

    private readonly string _dir;
    private readonly Func<string, GeoIpService.GeoInfo> _geo;
    private readonly Action<string> _lockFolder;
    private readonly Func<DateTime> _utcNow;
    private readonly object _disk = new(), _gate = new();
    private Dictionary<Key, Row> _table = new();
    private readonly HashSet<string> _texts = new();   // while reading, under _disk
    private readonly System.Threading.Timer _timer;
    private CancellationTokenSource _search = new();
    private long _leftOut;
    private volatile string _problem = "";
    private volatile bool _recording;
    private int _writing;
    private volatile bool _held;   // the last write failed: the timer tries again, not every connection
    private DateTime _tidied;
    private bool _disposed;

    public bool Recording => _recording;
    public int Days { get; private set; } = 30;

    private string SettingsPath => Path.Combine(_dir, "settings.txt");

    public ConnectionHistory(string profileFolder, Func<string, GeoIpService.GeoInfo> geo,
                             Action<string>? lockFolder = null, Func<DateTime>? utcNow = null)
    {
        _dir = Path.Combine(profileFolder, FolderName);
        _geo = geo;
        _lockFolder = lockFolder ?? DataFolderAccess.LockPrivate;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _timer = new System.Threading.Timer(_ => Write(), null, WriteEvery, WriteEvery);
        if (!Directory.Exists(_dir)) return;   // never started on this PC
        try
        {
            if (File.Exists(SettingsPath))
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    if (line == "recording=1") _recording = true;
                    if (line.StartsWith("days=", StringComparison.Ordinal) && int.TryParse(line[5..], out int d)
                        && Array.IndexOf(DayChoices, d) >= 0) Days = d;
                }
            _lockFolder(_dir);   // every start: an upgrade or a repair may have reset it
        }
        catch (Exception ex) { Stop("The history folder could not be protected", ex); }
    }

    private void Stop(string what, Exception ex)
    {
        _recording = false;
        _problem = $"{what} ({ex.Message}). Nothing is recorded.";
        DiagnosticLog.Log($"History: {what} - {ex.GetType().Name}: {ex.Message}. Recording is off.");
    }

    /// <summary>Starts or stops recording. What was recorded stays readable.</summary>
    public void SetRecording(bool on)
    {
        if (on == _recording) return;
        if (!on)
        {
            _recording = false;
            SaveSettings(false);
            Task.Run(Write);
            return;
        }
        try
        {
            Directory.CreateDirectory(_dir);
            _lockFolder(_dir);   // before the first row, never after
            _problem = "";
            _recording = true;
            SaveSettings(true);
        }
        catch (Exception ex) { Stop("The history folder could not be prepared", ex); }
    }

    public void SetDays(int days)
    {
        if (Array.IndexOf(DayChoices, days) < 0 || days == Days) return;
        Days = days;
        _tidied = default;
        if (Directory.Exists(_dir)) SaveSettings(_recording);
        Task.Run(Write);   // removes what is now too old
    }

    private void SaveSettings(bool recording) =>
        File.WriteAllText(SettingsPath, $"recording={(recording ? 1 : 0)}\ndays={Days}\n");

    /// <summary>One connection. Engine thread: no disk, no lookup beyond memory.</summary>
    public void Record(PacketVerdict p, string address, int port)
    {
        if (!_recording || address.Length == 0) return;
        if (GeoIpService.DescribeUnplaced(address) is "This PC (loopback)" or "Multicast" or "Reserved address") return;
        var key = new Key(ShownName.Safe(p.ExePath), address, ShownName.Safe(DnsObservations.DomainForIp(address)), port,
                          p.Protocol, p.Direction, p.Blocked);
        var now = _utcNow();
        bool full;
        lock (_gate)
        {
            if (!_table.TryGetValue(key, out var row))
            {
                // Written early at the limit; twice the limit means the disk cannot keep up.
                if (_table.Count >= MaxRowsInMemory * 2) { Interlocked.Increment(ref _leftOut); return; }
                _table[key] = row = new Row { First = now };
            }
            row.Last = now;
            row.Count++;
            row.Reason = ShownName.Safe(p.Reason);
            full = _table.Count >= MaxRowsInMemory;
        }
        if (full && !_held && Interlocked.Exchange(ref _writing, 1) == 0)
            Task.Run(() => { try { Write(); } finally { Volatile.Write(ref _writing, 0); } });
    }

    // ------------------------------------------------------------------ disk

    private string DayFile(DateTime utc) => Path.Combine(_dir, utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".tsv");

    private static DateTime? DayOf(string file) =>
        DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                               DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;

    /// <summary>The day files, oldest first.</summary>
    private List<(string File, DateTime Day, long Bytes)> DayFiles()
    {
        var list = new List<(string, DateTime, long)>();
        if (!Directory.Exists(_dir)) return list;
        foreach (var f in new DirectoryInfo(_dir).EnumerateFiles("*.tsv"))
            if (DayOf(f.Name) is { } day) list.Add((f.FullName, day, f.Length));
        list.Sort((a, b) => a.Item2.CompareTo(b.Item2));
        return list;
    }

    /// <summary>Appends the table to the day files, then keeps them within the limits.</summary>
    internal void Write()
    {
        lock (_disk)
        {
            Dictionary<Key, Row> rows;
            lock (_gate) { rows = _table; _table = new(); }
            bool held = false;
            foreach (var day in rows.GroupBy(r => r.Value.Last.Date).ToList())
                try
                {
                    Locate(day);
                    Append(DayFile(day.Key), day);
                }
                catch (Exception ex)
                {
                    held = true;
                    Keep(day);
                    DiagnosticLog.LogException("History.Write", ex);
                }
            _held = held;
            try { if (Directory.Exists(_dir)) Tidy(); }
            catch (Exception ex) { DiagnosticLog.LogException("History.Tidy", ex); }
        }
    }

    /// <summary>Back into the table, to be written with the next ones (0.99.260): another
    /// program can hold a day file open for a moment.</summary>
    private void Keep(IEnumerable<KeyValuePair<Key, Row>> rows)
    {
        lock (_gate)
            foreach (var (k, r) in rows)
                if (_table.Count < MaxRowsInMemory * 2 || _table.ContainsKey(k)) Add(_table, k, r);
                else Interlocked.Add(ref _leftOut, r.Count);
    }

    private void Locate(IEnumerable<KeyValuePair<Key, Row>> rows)
    {
        var known = new Dictionary<string, GeoIpService.GeoInfo>();
        foreach (var (k, r) in rows)
        {
            if (!known.TryGetValue(k.Address, out var g)) known[k.Address] = g = _geo(k.Address);
            r.Country = ShownName.Safe(g.Country);
            r.Network = ShownName.Safe(g.Owner);
        }
    }

    /// <summary>All of the rows or, on an error, none: they are written again later.</summary>
    private void Append(string file, IEnumerable<KeyValuePair<Key, Row>> rows)
    {
        long size = File.Exists(file) ? new FileInfo(file).Length : 0;
        if (size > MaxDayBytes * 9 / 10) size = Merge(file);   // makes room, when rows repeat
        long leftOut = 0;
        var text = new StringBuilder();
        foreach (var (k, r) in rows)
        {
            string line = Line(k, r);
            size += Encoding.UTF8.GetByteCount(line) + 1;
            if (size > MaxDayBytes) { leftOut += r.Count; continue; }
            text.Append(line).Append('\n');
        }
        using var f = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read, bufferSize: 0);
        long start = f.Length;
        try { f.Write(Encoding.UTF8.GetBytes(text.ToString())); }
        catch { try { f.SetLength(start); } catch { } throw; }   // a full disk: no half line, no row twice
        Interlocked.Add(ref _leftOut, leftOut);
    }

    /// <summary>One row per connection instead of one per five minutes.</summary>
    private long Merge(string file)
    {
        _texts.Clear();
        var all = new Dictionary<Key, Row>();
        foreach (var line in File.ReadLines(file))
            if (Parse(line) is var (k, r)) Add(all, k, r);
        File.WriteAllLines(file + ".tmp", all.Select(x => Line(x.Key, x.Value)));
        File.Move(file + ".tmp", file, overwrite: true);
        _texts.Clear();
        return new FileInfo(file).Length;
    }

    private static void Add(Dictionary<Key, Row> to, Key k, Row r)
    {
        if (!to.TryGetValue(k, out var have)) { to[k] = r; return; }
        if (r.First < have.First) have.First = r.First;
        if (r.Last >= have.Last) { have.Last = r.Last; have.Country = r.Country; have.Network = r.Network; have.Reason = r.Reason; }
        have.Count += r.Count;
    }

    /// <summary>Once a day: days past the chosen number go, and finished days are merged.
    /// The total limit is kept at every write, the oldest day first.</summary>
    private void Tidy()
    {
        var today = _utcNow().Date;
        var files = DayFiles();
        if (_tidied != today)
        {
            _tidied = today;
            foreach (var f in files.Where(f => f.Day < today.AddDays(-Days))) File.Delete(f.File);
            // Two days back: a file still holding part of the local "today" keeps its times.
            string mark = Path.Combine(_dir, "merged.txt");
            var done = DateTime.TryParse(File.Exists(mark) ? File.ReadAllText(mark) : "", CultureInfo.InvariantCulture,
                                         DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var m) ? m : DateTime.MinValue;
            files = DayFiles();
            foreach (var f in files.Where(f => f.Day > done && f.Day <= today.AddDays(-2))) Merge(f.File);
            if (files.Count > 0) File.WriteAllText(mark, today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            files = DayFiles();
        }
        long total = files.Sum(f => f.Bytes);
        foreach (var f in files)
        {
            if (total <= MaxTotalBytes || f.Day == today) break;
            File.Delete(f.File);
            total -= f.Bytes;
        }
    }

    // Unix seconds, count, B or A, then text without tabs or line breaks (ShownName.Safe).
    private static string Line(Key k, Row r) => string.Join('\t',
        (long)(r.First - DateTime.UnixEpoch).TotalSeconds, (long)(r.Last - DateTime.UnixEpoch).TotalSeconds, r.Count,
        k.Blocked ? 'B' : 'A', k.Direction, k.Protocol, k.Port, k.Address, r.Country, k.Site, k.Path, r.Network, r.Reason);

    /// <summary>Null for a damaged line: it costs one line, never the search.</summary>
    private (Key, Row)? Parse(string line)
    {
        // Paths, networks and reasons repeat on nearly every line: one copy of each.
        string Same(string s) { if (_texts.TryGetValue(s, out var have)) return have; _texts.Add(s); return s; }
        var c = line.Split('\t');
        if (c.Length != 13 || !long.TryParse(c[0], out long first) || !long.TryParse(c[1], out long last)
            || !long.TryParse(c[2], out long count) || !int.TryParse(c[6], out int port)
            || first < 0 || last < first || last > 253402300799 || count < 1 || c[3] is not ("A" or "B")) return null;
        return (new Key(Same(c[10]), c[7], Same(c[9]), port, Same(c[5]), Same(c[4]), c[3] == "B"),
                new Row { First = DateTime.UnixEpoch.AddSeconds(first), Last = DateTime.UnixEpoch.AddSeconds(last),
                          Count = count, Country = Same(c[8]), Network = Same(c[11]), Reason = Same(c[12]) });
    }

    // ---------------------------------------------------------------- reading

    /// <summary>One search at a time: a new one ends the one before it.</summary>
    public Task<HistoryResult> SearchAsync(HistoryQuery q)
    {
        var mine = new CancellationTokenSource();
        Interlocked.Exchange(ref _search, mine).Cancel();
        return Task.Run(() => { lock (_disk) try { return Search(q, mine.Token); } finally { _texts.Clear(); _texts.TrimExcess(); } });
    }

    private HistoryResult Search(HistoryQuery q, CancellationToken stop)
    {
        var groups = new Dictionary<(string, string, bool), HistoryHit>();
        string text = q.Text.Trim();
        var countries = new Dictionary<string, bool>();
        bool Has(string s) => s.Contains(text, StringComparison.OrdinalIgnoreCase);
        bool Matches(Key k, Row r)
        {
            if (r.Last < q.FromUtc || (q.Blocked is { } b && b != k.Blocked)) return false;
            if (text.Length == 0 || Has(k.Path) || Has(k.Site) || Has(k.Address) || Has(r.Network)) return true;
            if (!countries.TryGetValue(r.Country, out bool c))
                countries[r.Country] = c = r.Country.Length > 0
                    && (r.Country.Equals(text, StringComparison.OrdinalIgnoreCase) || Has(GeoData.CountryName(r.Country)));
            return c;
        }
        void Take(Key k, Row r)
        {
            if (!Matches(k, r)) return;
            var id = (k.Path, k.Site.Length > 0 ? k.Site : k.Address, k.Blocked);
            if (!groups.TryGetValue(id, out var h))
                groups[id] = h = new HistoryHit { App = Path.GetFileNameWithoutExtension(k.Path), Path = k.Path, Site = k.Site, Blocked = k.Blocked, FirstUtc = r.First };
            h.Count += r.Count;
            if (r.First < h.FirstUtc) h.FirstUtc = r.First;
            if (r.Last >= h.LastUtc)
            {
                h.LastUtc = r.Last; h.Country = r.Country; h.Network = r.Network; h.Reason = r.Reason;
                h.Protocol = k.Protocol; h.Direction = k.Direction; h.Port = k.Port;
            }
            int at = h.Addresses.IndexOf(k.Address);
            if (at == 0) return;
            if (at > 0) h.Addresses.RemoveAt(at);
            h.Addresses.Insert(0, k.Address);
            if (h.Addresses.Count > MaxAddresses) h.Addresses.RemoveAt(MaxAddresses);
        }

        var files = DayFiles();
        var result = new HistoryResult
        {
            DaysStored = files.Count, Bytes = files.Sum(f => f.Bytes), LeftOut = Interlocked.Read(ref _leftOut), Problem = _problem,
        };
        int n = 0;
        foreach (var f in files.Where(f => f.Day >= q.FromUtc.Date))
            foreach (var line in File.ReadLines(f.File))
            {
                if ((++n & 1023) == 0 && stop.IsCancellationRequested) return new HistoryResult { Replaced = true };
                if (Parse(line) is var (k, r)) Take(k, r);
            }

        // Not written yet: a connection made a moment ago is found.
        List<KeyValuePair<Key, Row>> fresh;
        lock (_gate)
            fresh = _table.Select(x => KeyValuePair.Create(x.Key, new Row
                { First = x.Value.First, Last = x.Value.Last, Count = x.Value.Count, Reason = x.Value.Reason })).ToList();
        Locate(fresh);
        foreach (var (k, r) in fresh) Take(k, r);

        result.Total = groups.Count;
        result.Rows = groups.Values.OrderByDescending(h => h.LastUtc).Take(MaxHits).ToList();
        return result;
    }

    /// <summary>Deletes everything recorded. Recording goes on if it was on.</summary>
    public Task ClearAsync()
    {
        _search.Cancel();
        return Task.Run(() =>
        {
            lock (_disk)
            {
                lock (_gate) _table = new();
                foreach (var f in DayFiles()) File.Delete(f.File);
                Interlocked.Exchange(ref _leftOut, 0);
            }
        });
    }

    /// <summary>Numbers only, for the diagnostics export.</summary>
    public string Report()
    {
        int waiting;
        lock (_gate) waiting = _table.Count;
        var files = DayFiles();
        return $"History: recording {(_recording ? "on" : "off")}, kept {Days} days; {files.Count} day(s), {files.Sum(f => f.Bytes) / 1048576.0:0.0} MB, "
             + $"{waiting:N0} row(s) not written yet, {Interlocked.Read(ref _leftOut):N0} connection(s) left out{(_problem.Length > 0 ? "; " + _problem : "")}.";
    }

    /// <summary>The last write. Before the engine closes: it still looks up locations.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Dispose();
        _search.Cancel();
        _recording = false;
        if (Directory.Exists(_dir)) Write();
    }
}
