namespace GunWall.Models;

// Display-only rows: each resolves theme brushes, so they live with the window
// rather than in GunWall.Core (which has no WPF dependency).

/// <summary>One row of the Traffic Breakdown card (Phase 5). BarWidth is the
/// pre-computed pixel width of the mini bar, relative to the column's max.
/// Dominant follows the same 60%-of-largest rule as the dashboard's top
/// talkers, so the accent marks the outlier in whatever is actually happening
/// rather than decorating every row.</summary>
public sealed record BreakRow(string Name, string Value, double BarWidth, string Tip, bool Dominant = false,
                             long Bytes = 0)   // raw, for the rolling figure (0.99.227)
{
    public System.Windows.Media.Brush BarBrush =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(
            Dominant ? "BlockText" : "TextTertiary");
}

/// <summary>A single connection event for the Packets Log (allowed or blocked).</summary>
public sealed class PacketLogEntry
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string AppName { get; set; } = "";
    public string ExePath { get; set; } = "";
    public string Protocol { get; set; } = "";
    public string Direction { get; set; } = "";
    public string RemoteEndpoint { get; set; } = "";
    public bool Blocked { get; set; }
    public string Action => Blocked ? "Blocked" : "Allowed";
    public string TimeText => Time.ToString("HH:mm:ss");

    /// <summary>§8: which rule produced this verdict (e.g. "App rule — Block").</summary>
    public string Reason { get; set; } = "";

    /// <summary>Green for allowed, red for blocked — bound by the action pill.</summary>
    /// <summary>Pill background behind the verdict. Paired with ActionBrush so
    /// the fill and the text always come from the same verdict.</summary>
    public System.Windows.Media.Brush ActionFill =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(
            Blocked ? "BlockFill" : "AllowFill");

    // Resolved from the theme rather than constructed from literals: these were
    // hardcoded before the palette existed, so they did not follow a theme change
    // and had drifted from the verdict colours the rest of the interface uses.
    public System.Windows.Media.Brush ActionBrush =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(
            Blocked ? "BlockText" : "AllowText");
}

/// <summary>One line of the History page's detail panel.</summary>
public sealed record HistoryDetail(string Label, string Value);

/// <summary>One row of the History page (0.99.258): a program and a site over the chosen range.</summary>
public sealed class HistoryRow
{
    public HistoryRow(GunWall.Services.HistoryHit hit) => Hit = hit;

    public GunWall.Services.HistoryHit Hit { get; }
    public DateTime Last => Hit.LastUtc;
    public string LastText => When(Hit.LastUtc);
    public string App => Hit.App.Length > 0 ? Hit.App : "(unknown)";
    public string Site => Hit.Site.Length > 0 ? Hit.Site : Hit.Addresses.FirstOrDefault() ?? "";
    public string Country => Hit.Country.Length > 0 ? GunWall.Services.GeoData.CountryName(Hit.Country)
                           : GunWall.Services.GeoIpService.DescribeUnplaced(Hit.Addresses.FirstOrDefault() ?? "");
    public long Times => Hit.Count;
    public string TimesText => Hit.Count.ToString("N0");
    public string Action => Hit.Blocked ? "Blocked" : "Allowed";
    public System.Windows.Media.Brush ActionFill =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(Hit.Blocked ? "BlockFill" : "AllowFill");
    public System.Windows.Media.Brush ActionBrush =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(Hit.Blocked ? "BlockText" : "AllowText");

    private static string When(DateTime utc)
    {
        var t = utc.ToLocalTime();
        return t.Date == DateTime.Today ? $"Today {t:HH:mm}"
             : t.Date == DateTime.Today.AddDays(-1) ? $"Yesterday {t:HH:mm}"
             : $"{t:d MMM} {t:HH:mm}";
    }

    /// <summary>The detail panel. Port, network and reason are those of the latest connection.</summary>
    public List<HistoryDetail> Details()
    {
        string port = Hit.Port == 0 ? Hit.Protocol : $"port {Hit.Port} ({Hit.Protocol})";
        var rows = new List<HistoryDetail>();
        void Add(string label, string value) { if (value.Length > 0) rows.Add(new(label, value)); }
        Add("Result", Action);
        Add("Why", Hit.Reason);
        Add("Times", TimesText);
        Add("First", When(Hit.FirstUtc));
        Add("Last", LastText);
        Add("Direction", Hit.Direction switch { "Out" => $"Outgoing, {port}", "In" => $"Incoming, {port} of this PC", _ => $"Not known, {port}" });
        Add("Country", Country);
        Add("Network", Hit.Network);
        Add(Hit.Addresses.Count == GunWall.Services.ConnectionHistory.MaxAddresses ? "Latest IPs" : "Address", string.Join("\n", Hit.Addresses));
        Add("File", Hit.Path);
        return rows;
    }
}

/// <summary>
/// One row of the dashboard's top-talkers list.
///
/// The bar's colour is decided against the largest row rather than a fixed
/// threshold, so it marks the outlier in whatever is actually happening: on a
/// quiet machine nothing is red, and on a busy one only the genuinely dominant
/// application is. A fixed threshold would either shout constantly or never.
/// </summary>
/// <summary>One row of the Overview's Top countries (0.99.234).</summary>
public sealed class TopCountryRow
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public double BarWidth { get; set; }
    public bool Dominant { get; set; }
    public string CountText => Count == 1 ? "1 destination" : $"{Count:N0} destinations";

    public System.Windows.Media.Brush BarBrush =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(
            Dominant ? "BlockText" : "TextTertiary");
}

public sealed class TopTalker
{
    public string Name { get; set; } = "";
    public long Bytes { get; set; }
    public double BarWidth { get; set; }
    public string SizeText => FormatBytes(Bytes);
    public bool Dominant { get; set; }

    public System.Windows.Media.Brush BarBrush =>
        (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(
            Dominant ? "BlockText" : "TextTertiary");

    private static string FormatBytes(long b) =>
        b >= 1073741824 ? $"{b / 1073741824.0:0.0} GB"
        : b >= 1048576  ? $"{b / 1048576.0:0.0} MB"
        : b >= 1024     ? $"{b / 1024.0:0.0} KB"
        : $"{b} B";
}
