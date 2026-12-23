using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;

namespace GunWall.Services;

/// <summary>
/// The last signature and hash seen for each program, for display only (0.99.246).
/// Reading it never touches the file, so a list may ask on every redraw; the window
/// checks its programs again every five minutes, which brings it up to date.
///
/// Saved between starts so the Applications list does not open on "Checking…". The
/// file sits in the user's own folder, where any of their programs can change it, so
/// nothing here may decide anything: <see cref="SignatureService.Verify"/> and
/// <see cref="HashService.Compute"/> keep their own caches and never read this one.
/// </summary>
public static class KnownFiles
{
    public sealed record Entry(long Size, long Ticks, SignatureInfo? Signature, string? Hash);

    private static readonly ConcurrentDictionary<string, Entry> Known = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object SaveLock = new();

    public static Entry? Get(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Known.TryGetValue(path, out var e) ? e : null;

    /// <summary>Records what was just read. A file that changed since loses what was
    /// known about its previous version.</summary>
    internal static void Remember(string path, long size, long ticks, SignatureInfo? signature = null, string? hash = null) =>
        Known.AddOrUpdate(path, new Entry(size, ticks, signature, hash), (_, old) =>
            old.Size == size && old.Ticks == ticks
                ? new Entry(size, ticks, signature ?? old.Signature, hash ?? old.Hash)
                : new Entry(size, ticks, signature, hash));

    public static void Save(string file)
    {
        try
        {
            lock (SaveLock)
            {
                File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(Known.ToArray()
                    .ToDictionary(kv => kv.Key, kv => kv.Value)));
                File.Move(file + ".tmp", file, overwrite: true);
            }
        }
        catch { /* a convenience: the next start says "Checking…" for a moment */ }
    }

    /// <summary>Takes back the entries whose file is unchanged. Anything read in this
    /// session already is newer and is kept.</summary>
    public static void Load(string file)
    {
        try
        {
            if (!File.Exists(file)) return;
            var saved = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(file));
            foreach (var (path, e) in saved ?? new())
            {
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length == e.Size && fi.LastWriteTimeUtc.Ticks == e.Ticks) Known.TryAdd(path, e);
            }
        }
        catch { /* missing or damaged: everything is read again */ }
    }
}
