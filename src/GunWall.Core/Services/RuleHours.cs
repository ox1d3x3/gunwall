using System.Text.Json.Serialization;
using GunWall.Models;

namespace GunWall.Services;

/// <summary>Some days of the week and a time from and to, in minutes after midnight. A line
/// that ends before it starts runs into the next day and belongs to the day it starts on; the
/// same time twice is a whole day.</summary>
public sealed class HoursLine
{
    /// <summary>Bit 0 is Monday, bit 6 Sunday.</summary>
    public int Days { get; set; }
    public int From { get; set; }
    public int To { get; set; }

    [JsonIgnore] public bool Valid => (Days & 127) != 0 && From is >= 0 and < 1440 && To is >= 0 and < 1440;

    /// <summary>Whether <paramref name="minute"/> of the week (0 is Monday 00:00) is in it.</summary>
    public bool Covers(int minute)
    {
        if (!Valid) return false;
        int length = To == From ? 1440 : (To - From + 1440) % 1440;
        for (int day = 0; day < 7; day++)
            if ((Days >> day & 1) == 1 && (minute - day * 1440 - From + 2 * RuleHours.Week) % RuleHours.Week < length) return true;
        return false;
    }
}

/// <summary>When a program has the internet, or a custom rule exists (0.99.263). The time is
/// always passed in. Not changed once it is in use: a new one replaces it.</summary>
public sealed class RuleHours
{
    public const int Week = 7 * 1440, MaxLines = 10;
    private static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

    /// <summary>False: only at these times. True: not at these times.</summary>
    public bool Except { get; set; }
    private List<HoursLine> _lines = new();
    public List<HoursLine> Lines { get => _lines; set => _lines = value?.Where(l => l != null).ToList() ?? new(); }   // a damaged profile

    /// <summary>Lines a damaged file made unreadable do not count; without any there is no time
    /// at which it is on.</summary>
    public bool IsOn(DateTime local)
    {
        int minute = ((int)local.DayOfWeek + 6) % 7 * 1440 + local.Hour * 60 + local.Minute;
        bool any = false, covered = false;
        foreach (var line in Lines)
        {
            any |= line.Valid;
            covered |= line.Covers(minute);
        }
        return any && covered != Except;
    }

    /// <summary>Whether it is on, and when that changes; null when it never does.</summary>
    public (bool On, DateTime? UntilUtc) Look(DateTime utc, TimeZoneInfo zone)
    {
        bool on = IsOn(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
        // Minute by minute in UTC: a clock change in between is then no special case.
        var t = new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);
        for (int i = 0; i < Week + 1440; i++)
        {
            t = t.AddMinutes(1);
            if (IsOn(TimeZoneInfo.ConvertTimeFromUtc(t, zone)) != on) return (on, t);
        }
        return (on, null);
    }

    /// <summary>Why these hours cannot be saved, or "".</summary>
    [JsonIgnore]
    public string Problem =>
        Lines.Count == 0 ? "Add at least one line." :
        Lines.Count > MaxLines ? $"At most {MaxLines} lines." :
        Lines.Any(l => (l.Days & 127) == 0) ? "Choose at least one day in every line." :
        Lines.Any(l => !l.Valid) ? "Write each time like 16:00." : "";

    /// <summary>"Mon-Fri 16:00-21:30, Sat Sun 10:00-22:00".</summary>
    [JsonIgnore]
    public string Text => (Except ? "not " : "") + string.Join(", ", Lines.Where(l => l.Valid).Select(l =>
        $"{DaysText(l.Days & 127)} {(l.From == l.To ? $"all day from {Clock(l.From)}" : $"{Clock(l.From)}-{Clock(l.To)}")}"));

    private static string DaysText(int days)
    {
        if (days == 127) return "every day";
        var parts = new List<string>();
        for (int d = 0; d < 7; d++)
        {
            if ((days >> d & 1) == 0) continue;
            int end = d;
            while (end < 6 && (days >> (end + 1) & 1) == 1) end++;
            if (end - d >= 2) { parts.Add($"{DayNames[d]}-{DayNames[end]}"); d = end; }
            else parts.Add(DayNames[d]);
        }
        return string.Join(" ", parts);
    }

    public static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    /// <summary>"21:30", or "Mon 16:00" on another day.</summary>
    public static string At(DateTime utc, TimeZoneInfo zone, DateTime nowUtc)
    {
        var t = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        string clock = Clock(t.Hour * 60 + t.Minute);
        return t.Date == TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date ? clock : $"{DayNames[((int)t.DayOfWeek + 6) % 7]} {clock}";
    }

    public static string At(DateTime utc) => At(utc, TimeZoneInfo.Local, DateTime.UtcNow);
}

/// <summary>The hours of one program. Kept apart from its rule: a program without one can have
/// hours, and they never change the rule.</summary>
public sealed class ProgramHours
{
    private string _name = "", _path = "";
    private RuleHours _hours = new();
    private List<ulong> _ids = new();
    public string ExecutablePath { get => _path; set => _path = value ?? ""; }   // a damaged profile, here and below
    public string DisplayName { get => _name; set => _name = ShownName.Safe(value); }
    public RuleHours Hours { get => _hours; set => _hours = value ?? new(); }
    /// <summary>Outside its hours now, with protection on; and when the hours change next.</summary>
    public bool Blocked { get; set; }
    public DateTime? UntilUtc { get; set; }
    public List<ulong> FilterIds { get => _ids; set => _ids = value ?? new(); }
}

/// <summary>
/// Keeps the filters in step with the clock (0.99.263). Asked once a second and after every
/// change; nothing here waits for a moment, so sleep, a restart and a corrected clock need no
/// handling of their own. What touches Windows is passed in.
/// </summary>
public sealed class HoursKeeper
{
    public const long RetryMs = 60_000;
    public static readonly TimeSpan WarnBefore = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Jump = TimeSpan.FromSeconds(90);

    private readonly Func<string, List<ulong>> _block;
    private readonly Func<CustomRule, List<ulong>> _install;
    private readonly Func<List<ulong>, List<ulong>> _remove;
    private DateTime _lastUtc;
    private string _zone = "";
    private StoreData? _data;
    private long? _refusedMs;
    private readonly Dictionary<string, DateTime> _told = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="block">Blocks a program; the filters made, none when it could not be.</param>
    /// <param name="install">Installs a custom rule; the same.</param>
    /// <param name="remove">Removes filters; the ones that are still there.</param>
    public HoursKeeper(Func<string, List<ulong>> block, Func<CustomRule, List<ulong>> install, Func<List<ulong>, List<ulong>> remove)
    {
        _block = block;
        _install = install;
        _remove = remove;
    }

    /// <summary>True when something changed that is to be saved.</summary>
    /// <param name="again">After a change: every end is worked out again and a refused filter
    /// tried at once.</param>
    /// <param name="programsOnly">While the other rules are being put back: the programs'
    /// blocks go in before any allow.</param>
    public bool Keep(StoreData d, DateTime utc, TimeZoneInfo zone, long nowMs, bool again, bool programsOnly = false)
    {
        // The clock was set, the PC slept, the time zone or the whole profile is another one.
        bool jumped = utc < _lastUtc || utc - _lastUtc > Jump || zone.Id != _zone || d != _data;
        if (jumped) { _told.Clear(); _seen.Clear(); }
        if (again) _seen.Clear();
        again |= jumped;
        if (!programsOnly) (_lastUtc, _zone, _data) = (utc, zone.Id, d);   // the custom rules have to see it too
        bool tryNow = again || _refusedMs == null || nowMs - _refusedMs >= RetryMs;
        if (tryNow) _refusedMs = null;
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        bool changed = false;

        foreach (var p in d.ProgramHours)
        {
            bool block = d.StrictMode && !p.Hours.IsOn(local) && !FirewallManager.IsOwnExecutable(p.ExecutablePath);
            if (again || block != p.Blocked || p.UntilUtc <= utc) changed |= p.UntilUtc != (p.UntilUtc = p.Hours.Look(utc, zone).UntilUtc);
            changed |= p.Blocked != block;
            var ids = Step(block, tryNow || !p.Blocked, p.FilterIds, () => _block(p.ExecutablePath), nowMs, ref changed);
            p.FilterIds = ids;
            p.Blocked = block;
        }
        if (programsOnly) return changed;
        foreach (var c in d.CustomRules)
        {
            if (c.Hours == null) continue;
            bool on = c.Hours.IsOn(local), wanted = on && c.Enabled && d.StrictMode;
            if (again || on != c.HoursOn || c.UntilUtc <= utc) changed |= c.UntilUtc != (c.UntilUtc = c.Hours.Look(utc, zone).UntilUtc);
            var ids = Step(wanted, tryNow || !c.HoursOn, c.FilterIds, () => _install(c), nowMs, ref changed);
            bool applied = wanted && ids.Count > 0;
            changed |= c.HoursOn != on || c.Applied != applied;
            c.FilterIds = ids;
            c.HoursOn = on;
            c.Applied = applied;
        }
        return changed;
    }

    private List<ulong> Step(bool wanted, bool tryNow, List<ulong> have, Func<List<ulong>> add, long nowMs, ref bool changed)
    {
        if (wanted == have.Count > 0 || wanted && !tryNow) return have;
        List<ulong> now;
        try { now = wanted ? add() : _remove(have); }
        catch (Exception ex)
        {
            DiagnosticLog.LogException("HoursKeeper", ex);
            now = have;
        }
        if (wanted && now.Count == 0) _refusedMs = nowMs;
        changed |= now.Count != have.Count;
        return now;
    }

    /// <summary>The notice has two lines for its title.</summary>
    public static string Short(string name) => name.Length > 18 ? name[..17].TrimEnd('.', ' ') + "\u2026" : name;

    /// <summary>Running programs that lose the internet within five minutes, each end once.
    /// Not a program that has none now.</summary>
    public List<(ProgramHours Program, int Minutes)> EndingSoon(StoreData d, DateTime utc, IReadOnlySet<string> running, Func<string, bool> allowed)
    {
        var soon = new List<(ProgramHours, int)>();
        if (!d.StrictMode) return soon;
        foreach (var p in d.ProgramHours)
        {
            if (p.Blocked || p.UntilUtc is not { } end || end <= utc || end - utc > WarnBefore) continue;
            if (_told.TryGetValue(p.ExecutablePath, out var told) && told == end) continue;
            if (!running.Contains(p.ExecutablePath) || !allowed(p.ExecutablePath)) continue;
            _told[p.ExecutablePath] = end;
            soon.Add((p, (int)Math.Ceiling((end - utc).TotalMinutes)));
        }
        return soon;
    }

    public static bool Newer(string path, string older) =>
        VersionedPaths.IsNewerVersionOf(path, older) || StorePackagePaths.IsNewerVersionOf(path, older);

    /// <summary>A program that updated into a new version folder keeps its hours, whoever
    /// signed it: they can only take away. Null when it has its own or there are none.</summary>
    public static ProgramHours? Follow(StoreData d, string path)
    {
        ProgramHours? from = null;
        foreach (var p in d.ProgramHours)
        {
            if (string.Equals(p.ExecutablePath, path, StringComparison.OrdinalIgnoreCase)) return null;
            if (Newer(path, p.ExecutablePath) && (from == null || Newer(p.ExecutablePath, from.ExecutablePath))) from = p;
        }
        if (from == null) return null;
        var next = new ProgramHours { ExecutablePath = path, DisplayName = from.DisplayName, Hours = from.Hours };
        d.ProgramHours = d.ProgramHours.Append(next).ToList();   // replaced, never changed: read without a lock
        return next;
    }

    /// <summary>The same for every program running, each looked at once.</summary>
    public List<ProgramHours> FollowRunning(StoreData d, IEnumerable<string> running)
    {
        var made = new List<ProgramHours>();
        foreach (var path in running)
            if (path.Length > 0 && _seen.Add(path) && Follow(d, path) is { } next) made.Add(next);
        return made;
    }
}
