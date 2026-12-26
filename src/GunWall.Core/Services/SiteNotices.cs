namespace GunWall.Services;

/// <summary>A site that one of GunWall's lists blocks (0.99.267).</summary>
/// <param name="List">"custom", "dns" (the DNS blocklist) or the key of a built-in list.</param>
/// <param name="Entry">What to take out of that list: the name, or the "*.example.com" that covers it.</param>
public sealed record SiteBlock(string Name, string List, string Entry)
{
    public const string Custom = "custom", Dns = "dns";
}

/// <summary>
/// What may have been blocked by a list, on its way from the DNS watch and the kernel events
/// to the engine thread, which knows the lists. In memory only, for about a second.
/// </summary>
public static class BlockedLookups
{
    public enum How
    {
        /// <summary>Answered with 0.0.0.0, as the hosts file does.</summary>
        Sink,
        /// <summary>No address came back, as with Windows' DNS policy.</summary>
        NoAnswer,
        /// <summary>A connection to this address was dropped, and by no rule GunWall can name.</summary>
        Dropped,
    }

    public const int Max = 256;
    /// <summary>The first of the two completions Windows reports for each lookup carries this
    /// status and no result, whatever the outcome (measured on Windows 11 26300).</summary>
    private const uint StillRunning = 87;

    private static readonly HashSet<(string What, How How)> _seen = new();
    private static volatile bool _on;

    /// <summary>Off, nothing is kept.</summary>
    public static bool On
    {
        get => _on;
        set { _on = value; if (!value) Drain(); }
    }

    public static void Saw(string name, uint status, List<uint> v4, List<string> v6)
    {
        if (!_on) return;
        if (v4.Count + v6.Count == 0)
        {
            if (status != StillRunning) Add(name.TrimEnd('.').ToLowerInvariant(), How.NoAnswer);
        }
        else if (v4.TrueForAll(a => a == 0) && v6.TrueForAll(a => a == "::"))
            Add(name.TrimEnd('.').ToLowerInvariant(), How.Sink);
    }

    public static void SawDrop(string address) { if (_on) Add(address, How.Dropped); }

    private static void Add(string what, How how)
    {
        if (what.Length == 0) return;
        lock (_seen) if (_seen.Count < Max) _seen.Add((what, how));
    }

    public static List<(string What, How How)> Drain()
    {
        lock (_seen)
        {
            if (_seen.Count == 0) return new();
            var all = _seen.ToList();
            _seen.Clear();
            return all;
        }
    }
}

/// <summary>
/// "Site blocked" notices (0.99.267): once per site and day, at most one a minute in the
/// corner, and the telemetry list on Alerts only - Windows asks for those names all day.
/// Engine thread only. The names are never written anywhere.
/// </summary>
public sealed class SiteNotices
{
    public const long DayMs = 24 * 60 * 60_000, CornerMs = 60_000;
    private readonly Dictionary<string, long> _told = new(StringComparer.OrdinalIgnoreCase);
    private long? _cornerMs;

    /// <param name="find">The block behind what was seen and the list in words, or null when it is not GunWall's.</param>
    /// <param name="nowMs">A clock that only moves forward.</param>
    public List<UpkeepNotice> Tick(List<(string What, BlockedLookups.How How)> seen,
                                   Func<string, BlockedLookups.How, (SiteBlock Site, string List)?> find, long nowMs)
    {
        var notices = new List<UpkeepNotice>();
        if (seen.Count == 0) return notices;
        foreach (var old in _told.Where(t => nowMs - t.Value >= DayMs).ToList()) _told.Remove(old.Key);
        foreach (var (what, how) in seen)
        {
            if (_told.ContainsKey(what)) continue;
            if (find(what, how) is not { } hit || !_told.TryAdd(hit.Site.Name, nowMs)) continue;
            bool corner = hit.Site.List != Models.BlocklistCatalog.Telemetry.Key
                          && (_cornerMs == null || nowMs - _cornerMs >= CornerMs);
            if (corner) _cornerMs = nowMs;
            string by = hit.Site.Entry == hit.Site.Name ? "" : $" ({hit.Site.Entry})";
            notices.Add(new UpkeepNotice("info", $"{hit.Site.Name} is blocked", $"By {hit.List}{by}.", Site: hit.Site, Corner: corner));
        }
        return notices;
    }
}
