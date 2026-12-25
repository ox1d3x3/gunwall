using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace GunWall.Services;

/// <summary>
/// Checks the project's GitHub releases for a newer version. Only reads the
/// latest release and its signature — no downloading or auto-installing — and returns
/// a result the UI can act on. A newer release that the project did not sign is not
/// offered at all (0.99.259). Best-effort: network or parse failures return a
/// descriptive, non-throwing result.
/// </summary>
public static class UpdateService
{
    // Current shipped version. Bump alongside the csproj <Version>.
    public const string CurrentVersion = "0.99.262";

    private const string ReleasesApi =
        "https://api.github.com/repos/ox1d3x3/gunwall/releases/latest";

    /// <summary>For the version check: a small JSON request that should be quick
    /// or not at all.</summary>
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 8 * 1024 * 1024 };

    /// <summary>For the installer download, which is around 190 MB.
    ///
    /// A SEPARATE client, because HttpClient.Timeout covers the whole operation
    /// rather than just the response headers. Sharing the 12-second client above
    /// would have aborted every download on every connection - 15 seconds at
    /// 100 Mbit/s, five minutes on a slow line - and reported it as a network
    /// failure rather than as the deadline it was.</summary>
    private static readonly HttpClient Downloader = new() { Timeout = TimeSpan.FromMinutes(30) };

    public sealed record Result(bool Ok, bool UpdateAvailable, string Latest, string Message)
    {
        /// <summary>Direct download URL of the release installer, or "" when there is
        /// no update to install.</summary>
        public string AssetUrl { get; init; } = "";
        /// <summary>Installer size in bytes, for the question before the download.</summary>
        public long AssetSize { get; init; }
        /// <summary>The installer's SHA-256, lowercase hex, from the release's signature -
        /// never from GitHub's own answer. "" when there is no update to install.</summary>
        public string AssetSha256 { get; init; } = "";
    }

    /// <summary>Hosts a release binary may be downloaded from.
    ///
    /// Pinned, and this is the important part of the whole feature. The download
    /// URL arrives inside a JSON response; GunWall then runs the result ELEVATED.
    /// If that response were ever tampered with - a compromised account, a proxy,
    /// a poisoned DNS answer - following the URL it names would hand administrator
    /// rights to whatever it pointed at.
    ///
    /// TLS makes that unlikely rather than impossible, and "unlikely" is not the
    /// standard for something that installs a firewall. The host is therefore
    /// checked against this list rather than trusted because it arrived over
    /// HTTPS.</summary>
    private static readonly string[] AllowedDownloadHosts =
    {
        "github.com",
        "objects.githubusercontent.com",   // where GitHub redirects asset downloads
        "release-assets.githubusercontent.com",
    };

    /// <summary>Downloads the installer, verifies it, and returns its path.
    ///
    /// Three things this deliberately does NOT do. It does not follow a URL to any
    /// host but this project's own. It does not accept a file whose SHA-256
    /// disagrees with the release. And it does not launch anything - the caller
    /// decides that, after seeing the verification result, because "downloaded"
    /// and "safe to run elevated" are different claims.
    ///
    /// Without a checksum from the release's signature nothing is downloaded.</summary>
    public static async Task<DownloadResult> DownloadInstallerAsync(
        Result release, CancellationToken ct = default)
    {
        if (!IsAllowedDownloadUrl(release.AssetUrl))
            return new DownloadResult(false, "",
                "The release did not provide a download from this project's own repository.");
        if (release.AssetSha256.Length != 64)
            return new DownloadResult(false, "", "The release is not signed.");

        // The version comes from a GitHub tag, which is a string from the same
        // response whose host is deliberately not trusted above. Putting it
        // straight into a path let a crafted tag such as "../../Users/Public/x"
        // write the downloaded installer outside the temp directory - and this
        // code then offers to run what it wrote, elevated.
        //
        // Pinning the host while trusting the tag was an inconsistent threat
        // model. Reduced to characters that can appear in a version and nothing
        // else; anything unexpected becomes a fixed name rather than an error,
        // since the file name carries no meaning beyond being recognisable.
        string safeVersion = new string(release.Latest
            .Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '-').ToArray());
        if (safeVersion.Length == 0 || safeVersion.Length > 32) safeVersion = "update";

        // A fresh directory per download, named unpredictably.
        //
        // The file is verified and then launched, and between those two moments it
        // sits on disk. At a predictable path, another process running as this
        // user could pre-create it, hold it, or replace it after the hash was
        // taken. A name nobody can guess removes that without needing to reason
        // about how likely it is.
        //
        // It also means a stale file from an interrupted download can never be
        // mistaken for a fresh one.
        string dir = Path.Combine(Path.GetTempPath(), "GunWall-update-" + Guid.NewGuid().ToString("N"));
        string dest = Path.Combine(dir, $"GunWall-{safeVersion}-setup.exe");

        // Belt to that brace: confirm the resolved path really is inside temp.
        string tempRoot = Path.GetFullPath(Path.GetTempPath());
        if (!Path.GetFullPath(dest).StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
            return new DownloadResult(false, "",
                "Refusing to write the download outside the temporary folder.");
        Directory.CreateDirectory(dir);
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, release.AssetUrl);
            // The version check sets one because the GitHub API rejects requests
            // without it. The asset host is more tolerant today, and relying on
            // that is the kind of assumption this project does not make.
            req.Headers.Add("User-Agent", "GunWall-Updater");

            using (var resp = await Downloader.SendAsync(req,
                       HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();

                // Redirects are followed by HttpClient, so the host is checked
                // again on whatever actually answered.
                string finalHost = resp.RequestMessage?.RequestUri?.Host ?? "";
                if (finalHost.Length > 0 &&
                    !AllowedDownloadHosts.Contains(finalHost, StringComparer.OrdinalIgnoreCase))
                    return new DownloadResult(false, "",
                        $"The download redirected to {finalHost}, which is not a "
                        + "GitHub release host. Nothing was saved.");

                using var netStream = await resp.Content.ReadAsStreamAsync(ct);
                using var file = File.Create(dest);
                var buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await netStream.ReadAsync(buffer, ct)) > 0)
                {
                    if ((read += n) > 1024L * 1024 * 1024)
                        throw new InvalidDataException("the file is far larger than an installer");
                    await file.WriteAsync(buffer.AsMemory(0, n), ct);
                }
            }

            string actual;
            using (var f = File.OpenRead(dest))
                actual = Convert.ToHexString(
                    await System.Security.Cryptography.SHA256.HashDataAsync(f, ct))
                    .ToLowerInvariant();

            if (!string.Equals(actual, release.AssetSha256, StringComparison.Ordinal))
            {
                try { File.Delete(dest); } catch { }
                return new DownloadResult(false, "",
                    "The downloaded file does not match the checksum in the release's "
                    + "signature. It has been deleted rather than run.");
            }

            return new DownloadResult(true, dest, "Downloaded and verified.");
        }
        catch (OperationCanceledException)
        {
            try { File.Delete(dest); } catch { }
            return new DownloadResult(false, "", "Download cancelled.");
        }
        catch (Exception ex)
        {
            try { File.Delete(dest); } catch { }
            return new DownloadResult(false, "", $"Download failed: {ex.Message}");
        }
    }

    /// <summary><c>Ok</c> means downloaded AND matching the signed checksum; anything
    /// else has no path.</summary>
    public sealed record DownloadResult(bool Ok, string Path, string Message);

    private static bool IsAllowedDownloadUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u)
        && u.Scheme == Uri.UriSchemeHttps
        && AllowedDownloadHosts.Contains(u.Host, StringComparer.OrdinalIgnoreCase);

    /// <summary>The release's installer, or empty when it has none.
    ///
    /// Matched on the name ending in "-setup.exe", which is what the Inno Setup
    /// script in tools/installer produces. Deliberately narrow: a release also
    /// carries the portable executable and the source archives.</summary>
    private static (string Name, string Url, long Size) FindAsset(JsonElement release, Func<string, bool> wanted)
    {
        if (release.TryGetProperty("assets", out var assets))
            foreach (var a in assets.EnumerateArray())
            {
                string name = a.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                if (!wanted(name) || !a.TryGetProperty("browser_download_url", out var d)) continue;
                string url = d.GetString() ?? "";
                return IsAllowedDownloadUrl(url)
                    ? (name, url, a.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0) : ("", "", 0);
            }
        return ("", "", 0);
    }

    public static async Task<Result> CheckAsync()
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, ReleasesApi);
            // GitHub requires a User-Agent.
            req.Headers.Add("User-Agent", "GunWall-UpdateChecker");
            req.Headers.Add("Accept", "application/vnd.github+json");

            using var resp = await Http.SendAsync(req);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new Result(true, false, CurrentVersion,
                    "No published releases yet — you're on the latest build.");
            if (!resp.IsSuccessStatusCode)
                return new Result(false, false, "",
                    $"Couldn't reach GitHub ({(int)resp.StatusCode}). Try again later.");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            return await ReadReleaseAsync(doc.RootElement, FetchSignatureAsync, ReleaseSignature.Read);
        }
        catch (Exception ex)
        {
            return new Result(false, false, "", $"Update check failed: {ex.Message}");
        }
    }

    /// <summary>What GitHub's description of the latest release amounts to. A newer release
    /// counts as an update only when its signature names the same version; its checksum is
    /// the only one used. Otherwise the answer says why, and gives no link: the page of a
    /// release that is not genuine is where the wrong file would be.</summary>
    internal static async Task<Result> ReadReleaseAsync(JsonElement release,
        Func<string, Task<string>> fetchSignature, Func<string, (string Version, string Sha256)?> readSignature)
    {
        string latest = NormalizeVersion(release.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "");
        if (CompareVersions(latest, CurrentVersion) <= 0)
            return new Result(true, false, latest, $"You're up to date (v{CurrentVersion}).");

        var setup = FindAsset(release, n => n.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase));
        var signature = FindAsset(release, n => n == setup.Name + ".sig");
        if (setup.Url.Length == 0 || signature.Url.Length == 0)
            return new Result(true, false, latest,
                $"Version {latest} is not signed yet, so GunWall will not install it. Try again later.");

        // A failure to fetch it throws: a failed check, which changes nothing.
        var signed = readSignature(await fetchSignature(signature.Url));
        if (signed == null || CompareVersions(signed.Value.Version, latest) != 0)
            return new Result(true, false, latest,
                $"The signature of version {latest} is not valid, so GunWall will not install it. "
                + "The release may not be genuine.");

        return new Result(true, true, latest, $"Version {latest} is available (you have {CurrentVersion}).")
        {
            AssetUrl = setup.Url,
            AssetSize = setup.Size,
            AssetSha256 = signed.Value.Sha256,
        };
    }

    /// <summary>At most one byte more than a signature file may have, so a larger one is
    /// refused for its form.</summary>
    internal static async Task<string> FetchSignatureAsync(string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("User-Agent", "GunWall-UpdateChecker");
        using var limit = new CancellationTokenSource(Http.Timeout);   // HttpClient's own ends at the headers here
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        resp.EnsureSuccessStatusCode();
        if (!IsAllowedDownloadUrl(resp.RequestMessage?.RequestUri?.AbsoluteUri ?? ""))
            throw new InvalidDataException("the signature was sent from another site");
        using var body = await resp.Content.ReadAsStreamAsync(limit.Token);
        var buffer = new byte[ReleaseSignature.MaxBytes + 1];
        int read = await body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, limit.Token);
        return System.Text.Encoding.ASCII.GetString(buffer, 0, read);
    }

    private static string NormalizeVersion(string tag)
    {
        // Shown to the user and made into a file name, so nothing but a version gets through.
        var m = System.Text.RegularExpressions.Regex.Match(tag ?? "", @"\A\s*[vV]?([0-9]{1,5}(\.[0-9]{1,5}){0,3})\s*\z");
        return m.Success ? m.Groups[1].Value : "0.0.0";
    }

    /// <summary>Returns &gt;0 if a is newer, &lt;0 if older, 0 if equal.</summary>
    /// <summary>True when <paramref name="version"/> is newer than the running
    /// build. Public so stale pending-update state can be recognised at startup
    /// using the same comparison the check itself uses.</summary>
    public static bool IsNewer(string version) =>
        CompareVersions(NormalizeVersion(version), CurrentVersion) > 0;

    private static int CompareVersions(string a, string b)
    {
        var pa = a.Split('.');
        var pb = b.Split('.');
        int len = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < len; i++)
        {
            int na = i < pa.Length && int.TryParse(pa[i], out int x) ? x : 0;
            int nb = i < pb.Length && int.TryParse(pb[i], out int y) ? y : 0;
            if (na != nb) return na.CompareTo(nb);
        }
        return 0;
    }
}
