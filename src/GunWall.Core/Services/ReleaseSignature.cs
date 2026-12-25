using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace GunWall.Services;

/// <summary>
/// Reads the signature file published beside an installer (0.99.259).
///
/// The installer and its checksum both come from GitHub, so they prove nothing against
/// someone who controls the account. The private keys are never there: a release that one
/// of them did not sign is not installed.
/// </summary>
internal static class ReleaseSignature
{
    /// <summary>The project's public keys (ECDSA P-256, SubjectPublicKeyInfo, base64): the
    /// main key, then the spare that takes over if the main one is lost. A release signed by
    /// either is accepted; with no key here, none is.</summary>
    private static readonly string[] PublicKeys =
    {
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEylkAXS3A6FvBmgFM5umeqtbxr1RwQZ9akVAMPNE7YqtBq9YHcrkuYTN/pd3n2YZH/IBkF8x8MVz1x583xiDcmA==",   // main
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEIO5U+XGfOVax45Qe3CY+En8ng9pib+TaOzSTUgfYOD05714UuhMYuBvvOx43nNABGu2xkoQDlkI+bUZCXxHJqg==",   // spare
    };

    internal const int MaxBytes = 4096;

    /// <summary>The version and installer checksum the project signed, or null when the
    /// file is not exactly in its form or neither key signed it.</summary>
    internal static (string Version, string Sha256)? Read(string file) => Read(file, PublicKeys);

    internal static (string Version, string Sha256)? Read(string file, string[] publicKeys)
    {
        var m = Regex.Match(file,
            @"\A(GunWall release\nversion ([0-9]{1,5}(?:\.[0-9]{1,5}){2,3})\nsha256 ([0-9a-f]{64})\n)signature ([A-Za-z0-9+/]{86}==)\n?\z");
        if (!m.Success) return null;

        byte[] signed = Encoding.ASCII.GetBytes(m.Groups[1].Value);
        byte[] signature = Convert.FromBase64String(m.Groups[4].Value);
        foreach (string key in publicKeys)
        {
            if (key.Length == 0) continue;
            using var ec = ECDsa.Create();
            ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            if (ec.VerifyData(signed, signature, HashAlgorithmName.SHA256))
                return (m.Groups[2].Value, m.Groups[3].Value);
        }
        return null;
    }
}
