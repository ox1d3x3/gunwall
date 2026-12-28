namespace GunWall.Services;

/// <summary>Fine; to look at (counted); optional (never counted); or not readable.</summary>
public enum SecurityState { LookAt, Unknown, Optional, Fine }

/// <summary>One line of the security check. Button is "" when there is nothing to press.</summary>
public sealed record SecurityRow(string Key, string Name, SecurityState State, string Text, string Button = "")
{
    public string ButtonName => $"{Name}: {Button}";   // for a screen reader: several say "Turn on"
}

/// <summary>What the check is decided from. Null means it could not be read.</summary>
public sealed record SecurityFacts
{
    public bool? Protecting { get; init; }
    public bool Paused { get; init; }
    public bool Lockdown { get; init; }
    /// <summary>False until the filters were counted: then there is no line about them.</summary>
    public bool FiltersCounted { get; init; }
    /// <summary>Zero expected is the engine's answer for "could not look".</summary>
    public int FiltersExpected { get; init; }
    public int FiltersMissing { get; init; }
    public bool? ServiceInstalled { get; init; }
    public bool ServiceEnabled { get; init; }
    public bool ServiceRunning { get; init; }
    /// <summary>An unanswered popup allows the program: allow by default AND a time limit.</summary>
    public bool? PopupAllows { get; init; }
    public bool? TamperWatch { get; init; }
    /// <summary>On for every network, off for every network, or null.</summary>
    public WindowsFirewallService.FirewallState? WindowsFirewall { get; init; }
    /// <summary>The version waiting, "" for none.</summary>
    public string? NewerVersion { get; init; }
    /// <summary>The window uses the background service: Protect settings needs that.</summary>
    public bool UsesService { get; init; }
    public bool? ProtectSettings { get; init; }
    public bool? NetworkModes { get; init; }
}

/// <summary>
/// The security check (0.99.260): is anything important off, and how is it turned on?
/// Facts in, lines out; it reads nothing and changes nothing itself. What could not be
/// read says so and is never called fine.
/// </summary>
public static class SecurityCheck
{
    /// <summary>The lines, those that need attention first.</summary>
    public static List<SecurityRow> Rows(SecurityFacts f)
    {
        var rows = new List<SecurityRow>();
        void Add(string key, string name, SecurityState state, string text, string button = "") =>
            rows.Add(new SecurityRow(key, name, state, text, button));
        void Unknown(string key, string name) => Add(key, name, SecurityState.Unknown, "Not known. It could not be read.");

        const string protection = "Protection";
        if (f.Protecting is not { } on) Unknown("protection", protection);
        else if (f.Lockdown) Add("protection", protection, SecurityState.Fine, "Lockdown is on. Everything is blocked.");
        else if (f.Paused) Add("protection", protection, SecurityState.LookAt, "Paused. New programs are not blocked until it resumes.", "Resume");
        else if (on) Add("protection", protection, SecurityState.Fine, "On. A new program is blocked until you allow it.");
        else Add("protection", protection, SecurityState.LookAt, "Monitoring only. New programs connect without being asked about.", "Turn on");
        bool protecting = f.Protecting == true && !f.Paused || f.Lockdown;

        const string filters = "Filters in Windows";
        if (protecting && f.FiltersCounted)
        {
            if (f.FiltersExpected <= 0) Unknown("filters", filters);
            else if (f.FiltersMissing > 0)
                Add("filters", filters, SecurityState.LookAt, $"{f.FiltersMissing:N0} of {f.FiltersExpected:N0} are missing from Windows.", "Put them back");
            else Add("filters", filters, SecurityState.Fine, $"All {f.FiltersExpected:N0} are in place.");
        }

        const string service = "Background service";
        if (f.ServiceInstalled is not { } installed) Unknown("service", service);
        else if (!installed) Add("service", service, SecurityState.Optional, "Optional. Needs the installed version of GunWall.");
        else if (!f.ServiceEnabled) Add("service", service, SecurityState.LookAt, "Off. Nothing watches while GunWall is closed.", "Turn on");
        else if (!f.ServiceRunning) Add("service", service, SecurityState.LookAt, "Stopped. Nothing watches while GunWall is closed.", "Turn on");
        else Add("service", service, SecurityState.Fine, "On. It watches while GunWall is closed.");

        const string popup = "Popup time limit";
        if (f.PopupAllows is not { } allows) Unknown("popup", popup);
        else if (allows) Add("popup", popup, SecurityState.LookAt, "When its time is up, a popup allows the program.", "Block instead");
        else Add("popup", popup, SecurityState.Fine, "A popup nobody answers never allows the program.");

        const string tamper = "Tamper watch";
        if (f.TamperWatch is not { } watch) Unknown("tamper", tamper);
        else if (!watch) Add("tamper", tamper, SecurityState.LookAt, "Off. Filters another program removes are not noticed.", "Turn on");
        else Add("tamper", tamper, SecurityState.Fine, "On. Filters another program removes are put back.");

        const string windows = "Windows Firewall";
        if (f.WindowsFirewall is not { Domain: { } domain, Private: { } home, Public: { } open }) Unknown("winfw", windows);
        else if (domain && home && open) Add("winfw", windows, SecurityState.Fine, "On for every network.");
        else
        {
            string off = domain || home || open ? "Off for some networks" : "Off";
            if (protecting) Add("winfw", windows, SecurityState.Optional, $"Optional. {off}; GunWall protects this PC.", "Turn on");
            else Add("winfw", windows, SecurityState.LookAt, f.Protecting is null ? $"{off}." : $"{off}, and GunWall is not protecting this PC.", "Turn on");
        }

        const string updates = "Updates";
        if (f.NewerVersion is not { } newer) Unknown("update", updates);
        else if (newer.Length > 0) Add("update", updates, SecurityState.LookAt, $"Version {newer} is waiting.", "Update now");
        else Add("update", updates, SecurityState.Fine, "No newer version is waiting.");

        const string protect = "Protect settings";
        if (!f.UsesService) Add("protect", protect, SecurityState.Optional, "Optional. Works while the window uses the background service.");
        else if (f.ProtectSettings is not { } locked) Unknown("protect", protect);
        else if (locked) Add("protect", protect, SecurityState.Fine, "On. Loosening protection asks for an administrator.");
        else Add("protect", protect, SecurityState.Optional, "Optional. Asks for an administrator before protection is made looser.", "Turn on");

        const string networks = "Public networks";
        if (f.NetworkModes is not { } modes) Unknown("networks", networks);
        else if (modes) Add("networks", networks, SecurityState.Fine, "On. Network drives work only on a network marked as home.");
        else Add("networks", networks, SecurityState.Optional, "Optional. Closes this PC to others, and turns network drives off, on a network that is not your home.", "Turn on");

        return rows.OrderBy(r => r.State).ToList();   // stable: the order above within each state
    }

    /// <summary>The card's right-hand side.</summary>
    public static string Headline(IReadOnlyList<SecurityRow> rows) => Say(rows, "1 thing to look at", "things to look at", "Everything important is on");

    /// <summary>The Overview's line.</summary>
    public static string Short(IReadOnlyList<SecurityRow> rows) => Say(rows, "1 to look at", "to look at", "all fine");

    private static string Say(IReadOnlyList<SecurityRow> rows, string one, string many, string fine)
    {
        int look = rows.Count(r => r.State == SecurityState.LookAt), unknown = rows.Count(r => r.State == SecurityState.Unknown);
        return look == 1 ? one : look > 1 ? $"{look} {many}" : unknown > 0 || rows.Count == 0 ? $"{unknown} not known" : fine;
    }
}
