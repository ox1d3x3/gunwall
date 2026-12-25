namespace GunWall.Services;

/// <summary>
/// How many kernel events this PC makes, in numbers only (0.99.257): written to the log
/// at midnight and when detection stops, and part of the diagnostics export. "Rows" are
/// different combinations of program, address, port, protocol, direction and verdict.
/// Not thread-safe: engine context only.
/// </summary>
internal sealed class EventTally
{
    private const int MaxRows = 200_000;
    private static readonly TimeSpan Slot = TimeSpan.FromMinutes(5);

    private readonly HashSet<int> _dayRows = new(), _slotRows = new();
    private DateTime _day, _since, _slot, _minute;
    private long _allowed, _blocked, _other, _slotTotal;
    private int _thisMinute, _busiest;

    /// <summary>Events passed over because too many were waiting. Set from the kernel's thread.</summary>
    public long Skipped;

    public void Add(DateTime now, bool? dropped, PacketVerdict p, string remote, int port)
    {
        if (now.Date != _day) { Log(); Reset(now); }
        if (dropped == true) _blocked++; else if (dropped == false) _allowed++; else _other++;

        var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        if (minute != _minute) { _minute = minute; _thisMinute = 0; }
        _busiest = Math.Max(_busiest, ++_thisMinute);

        // Nothing to look up later: no address, or one that names no single computer.
        if (remote.Length == 0 || GeoIpService.DescribeUnplaced(remote) is "Multicast" or "Reserved address") return;
        int row = HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(p.ExePath), remote, port, p.Protocol, p.Direction, p.Blocked);
        if (_dayRows.Count < MaxRows) _dayRows.Add(row);
        var slot = new DateTime(now.Ticks - now.Ticks % Slot.Ticks);
        if (slot != _slot) { _slot = slot; _slotRows.Clear(); }
        if (_slotRows.Count < MaxRows && _slotRows.Add(row)) _slotTotal++;
    }

    public string Report() => _day == default ? $"Kernel events: none yet, {Interlocked.Read(ref Skipped):N0} skipped."
        : $"Kernel events since {_since:yyyy-MM-dd HH:mm}: {_allowed:N0} allowed, {_blocked:N0} blocked, {_other:N0} without a verdict; "
        + $"busiest minute {_busiest:N0}; {_dayRows.Count:N0} different rows, {_slotTotal:N0} counted anew every 5 minutes; {Interlocked.Read(ref Skipped):N0} skipped since the start.";

    public void Log() { if (_day != default) DiagnosticLog.Log(Report()); }

    private void Reset(DateTime now)
    {
        _day = now.Date; _since = now;
        _dayRows.Clear(); _slotRows.Clear();
        _allowed = _blocked = _other = _slotTotal = 0;
        _busiest = _thisMinute = 0;
    }
}
