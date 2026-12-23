using System.IO;
using System.Security.Cryptography;
using System.Collections.Concurrent;

namespace GunWall.Services;

/// <summary>
/// Computes and caches SHA-256 hashes of executables: for VirusTotal, and so a blocked
/// program stays blocked when it is copied elsewhere. Cached by path, size and write
/// time, so a replaced file is hashed again and repeated lookups cost only a stat.
/// </summary>
public static class HashService
{
    private sealed record CacheKey(string Path, long Size, long Ticks);
    private static readonly ConcurrentDictionary<CacheKey, string> Cache = new();

    /// <summary>
    /// Returns the uppercase hex SHA-256 of the file, or empty string if it
    /// cannot be read. Never throws.
    /// </summary>
    public static string Compute(string exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return "";
        long size = 0, ticks = 0;
        string hex = "";   // locked, missing, or access-denied — treat as unknown
        try
        {
            var fi = new FileInfo(exePath);
            if (fi.Exists)
            {
                (size, ticks) = (fi.Length, fi.LastWriteTimeUtc.Ticks);
                var key = new CacheKey(exePath, size, ticks);
                if (Cache.TryGetValue(key, out var cached)) hex = cached;
                else
                {
                    using var stream = File.OpenRead(exePath);
                    using var sha = SHA256.Create();
                    hex = Convert.ToHexString(sha.ComputeHash(stream)); // uppercase, no dashes
                    Cache[key] = hex;
                }
            }
        }
        catch { }
        KnownFiles.Remember(exePath, size, ticks, hash: hex);
        return hex;
    }

    /// <summary>The hash if this file was read already, "" if it could not be, else
    /// null. Never reads the file. Display only - see <see cref="KnownFiles"/>.</summary>
    public static string? IfKnown(string? exePath) => KnownFiles.Get(exePath)?.Hash;

    /// <summary>Short, display-friendly form: first 12 hex chars.</summary>
    public static string Short(string fullHash) =>
        string.IsNullOrEmpty(fullHash) ? "\u2014" : fullHash[..Math.Min(12, fullHash.Length)];
}
