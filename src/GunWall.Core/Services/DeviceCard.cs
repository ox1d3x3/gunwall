using System.Globalization;
using GunWall.Models;

namespace GunWall.Services;

/// <param name="Action">What its button does, or "" without one.</param>
public sealed record DeviceFact(string Label, string Value, string Action = "", string ActionName = "");

/// <summary>What the panel of the Network Scanner says about one device (0.99.279).</summary>
public sealed record DeviceCard(string Title, string Sub, bool Blocked, string Status, List<DeviceFact> Facts, List<DeviceFact> Talking,
                                string Button, bool CanPress, string Reason, string Info)
{
    private const int MaxTalking = 8;

    /// <summary>What to call it: its own name, the user's note, who made it.</summary>
    public static string NameOf(NetworkScanner.Device d) =>
        new[] { d.Name, d.Note, d.Host, d.Vendor }.FirstOrDefault(s => s.Trim().Length > 0) is { } name ? ShownName.Safe(name) : "";

    /// <param name="seen">Its addresses, and why it cannot be blocked. Null while that is being read.</param>
    /// <param name="times">When a scan found it first and last, if one did.</param>
    /// <param name="web">Its web page, if it has one.</param>
    /// <param name="shares">IPv4 addresses the last scan found with this hardware address.</param>
    public static DeviceCard Of(NetworkScanner.Device d, BlockedDeviceRow? blocked, (List<string> Addresses, string WhyNot)? seen,
                                List<string> shares, IEnumerable<ConnectionInfo> connections, bool busy, SeenDevices.Times? times = null, string web = "")
    {
        var addresses = shares.Append(d.Ip).Concat(blocked?.Addresses ?? new()).Concat(seen?.Addresses ?? new())
            .Where(a => a.Length > 0).Distinct().OrderBy(a => a.Contains(':')).ToList();
        string title = NameOf(d) is { Length: > 0 } own ? own : blocked?.Name ?? (d.Ip.Length > 0 ? d.Ip : d.Mac);

        var facts = new List<DeviceFact>();
        void Fact(string label, string value, string action = "", string name = "") { if (value.Length > 0 || action == "Edit") facts.Add(new(label, string.Join("\n", value.Split('\n').Select(ShownName.Safe)), action, name)); }
        Fact("Hardware", d.Mac, "Copy", "Copy the hardware address");
        Fact("Maker", d.Vendor);
        Fact("Model", d.Model);
        Fact("Host", d.Host);
        Fact("System", d.Os);
        Fact("Addresses", string.Join("\n", addresses), "Copy", "Copy the addresses");
        if (blocked == null && web.Length > 0) Fact("Web page", web, "Open", "Open its web page in your browser");
        if (times != null)
        {
            string When(DateTime utc, string format) => utc.ToLocalTime().ToString(format, CultureInfo.CurrentCulture);
            Fact("First seen", When(times.First, "d MMM yyyy"));
            Fact("Last seen", blocked?.Here == true ? "Now" : When(times.Last, "d MMM yyyy, HH:mm"));
        }
        if (d.Mac.Length > 0) Fact("Note", d.Note, "Edit", "Edit the note");

        var here = addresses.ToHashSet();
        var talking = connections.Where(c => c.ProcessId != Environment.ProcessId && here.Contains(Plain(c.RemoteAddress))).GroupBy(c => (c.ProcessName, c.RemotePort))
            .OrderBy(g => g.Key.ProcessName, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key.RemotePort)
            .Select(g => new DeviceFact(string.IsNullOrEmpty(g.Key.ProcessName) ? "(unknown)" : ShownName.Safe(g.Key.ProcessName), ":" + g.Key.RemotePort)).ToList();
        if (talking.Count == 0) talking.Add(new("Nothing right now.", ""));
        else if (talking.Count > MaxTalking) talking = talking.Take(MaxTalking).Append(new($"and {talking.Count - MaxTalking} more", "")).ToList();

        var status = new List<string>();
        if (blocked != null)
        {
            status.Add("Blocked since " + blocked.SinceUtc.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture) + ".");
            if (blocked.Note.Length > 0) status.Add(blocked.Note);
        }
        if (shares.Count > 1) status.Add($"{shares.Count} devices share this hardware address. " + (blocked != null ? "All are blocked." : "Blocking one blocks all."));
        if (d.MacIsRandom) status.Add("This device uses a random hardware address. If it changes, the block and the note no longer fit it.");

        string why = blocked != null ? "" : d.Mac.Length == 0 ? "This device has no hardware address GunWall can follow." : seen?.WhyNot ?? "";
        return new(title, d.Ip.Length > 0 && d.Ip != title ? d.Ip : "", blocked != null, string.Join("\n", status), facts, talking,
            blocked != null ? "Allow this device" : "Block this device", !busy && (blocked != null || seen != null && why.Length == 0), why,
            blocked != null ? "Removes the block. Your other rules decide again."
                            : "This PC and this device can no longer reach each other. The device keeps its own Wi-Fi and internet: only your router can take that away.");
    }

    /// <summary>A connection's address as the network writes it: without the adapter, and IPv4 as IPv4.</summary>
    private static string Plain(string? address)
    {
        address ??= "";
        int scope = address.IndexOf('%');
        if (scope > 0) address = address[..scope];
        return address.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase) ? address[7..] : address;
    }
}
