using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace GunWall.Services;

/// <summary>
/// When each device was first and last found by the network scan (0.99.281), for the New mark and the
/// details. It says who was in the house and when, so it is kept for this Windows user only, beside
/// ui.json, and is not part of a profile, a backup, a Diagnostics export or the log.
/// </summary>
public sealed class SeenDevices
{
    public sealed record Times(DateTime First, DateTime Last);

    private sealed class Store
    {
        /// <summary>The first scan that finished. What it found was there before GunWall looked.</summary>
        public DateTime? Started { get; set; }
        public Dictionary<string, Times> Devices { get; set; } = new();
    }

    public const int Most = 1000;   // phones make up new addresses, so the list would only grow
    private static readonly TimeSpan NewFor = TimeSpan.FromDays(1);

    private readonly string _path;
    private readonly bool _readable = true;
    private readonly Store _data = new();

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(UiPrefsStore.DefaultPath)!, "devices.json");

    public SeenDevices(string path)
    {
        _path = path;
        try
        {
            if (!File.Exists(path) || JsonSerializer.Deserialize<Store>(File.ReadAllText(path)) is not { Devices: not null } read) return;
            foreach (var (key, times) in read.Devices)
                if (DeviceKeeper.ValidMac(key) && times != null) _data.Devices[key] = times;
            if (_data.Devices.Count > 0) _data.Started = read.Started;
        }
        catch (JsonException) { DiagnosticLog.Log("Seen devices: the list is damaged and starts anew."); }
        catch (Exception ex)
        {
            _readable = false;   // it may be whole: not written over
            DiagnosticLog.Log($"Seen devices: the list could not be read ({ex.GetType().Name}); it is left as it is.");
        }
    }

    /// <param name="at">The start of the scan (UTC), the same for all it finds.</param>
    public void Found(string mac, DateTime at)
    {
        string key = FirewallManager.MacKey(mac);
        if (DeviceKeeper.ValidMac(key)) _data.Devices[key] = new(_data.Devices.TryGetValue(key, out var was) ? was.First : at, at);
    }

    /// <summary>Only after a scan that finished: the next one would call everything new that a failed first one missed.</summary>
    public void ScanDone(DateTime at)
    {
        _data.Started ??= at;
        foreach (var old in _data.Devices.OrderByDescending(d => d.Value.Last).Skip(Most).Select(d => d.Key).ToList()) _data.Devices.Remove(old);
        if (!_readable) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_data));
            File.Move(_path + ".tmp", _path, overwrite: true);
        }
        catch (Exception ex) { DiagnosticLog.Log($"Seen devices: the list could not be saved ({ex.GetType().Name})."); }
    }

    public Times? Of(string mac) => _data.Devices.GetValueOrDefault(FirewallManager.MacKey(mac));

    /// <summary>Found for the first time within the last day, and not by the very first scan.</summary>
    public bool IsNew(string mac, DateTime now) =>
        _data.Started is { } started && Of(mac) is { } times && times.First > started && (now - times.First).Duration() < NewFor;
}

/// <summary>Whether a device has a web page (0.99.281): a router, a printer, a NAS.</summary>
public static class DeviceWeb
{
    /// <summary>Its address, or "". HTTP first: a device that wants HTTPS sends the browser there itself,
    /// and one that does not has a certificate that no browser accepts.</summary>
    public static async Task<string> FindAsync(string ip, int milliseconds = 1500, int http = 80, int https = 443)
    {
        if (!IPAddress.TryParse(ip, out var at) || at.AddressFamily != AddressFamily.InterNetwork) return "";
        var answers = await Task.WhenAll(Answers(at, http, milliseconds), Answers(at, https, milliseconds)).ConfigureAwait(false);
        return answers[0] ? $"http://{at}/" : answers[1] ? $"https://{at}/" : "";
    }

    private static async Task<bool> Answers(IPAddress at, int port, int milliseconds)
    {
        // Closed with a reset: nothing of it stays in the list of connections.
        using var s = new Socket(at.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { LingerState = new(true, 0) };
        using var stop = new CancellationTokenSource(milliseconds);
        try { await s.ConnectAsync(new IPEndPoint(at, port), stop.Token).ConfigureAwait(false); return true; }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException) { return false; }
    }
}
