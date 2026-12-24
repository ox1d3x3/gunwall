namespace GunWall.Services;

/// <summary>
/// Names that come from outside - programs, devices, hosts - made safe to show
/// (0.99.250). Text-direction characters reorder what follows them: a file called
/// photo[U+202E]gpj.exe is drawn as photoexe.jpg, in the very question that asks
/// whether to allow it. Only for display: rules keep the real path.
/// </summary>
public static class ShownName
{
    /// <summary>Control and text-direction characters become a visible mark (U+FFFD).
    /// Letters of right-to-left scripts are unchanged.</summary>
    public static string Safe(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        foreach (char c in text)
            if (Misleading(c))
                return string.Create(text.Length, text, static (to, from) =>
                {
                    for (int i = 0; i < to.Length; i++) to[i] = Misleading(from[i]) ? '\uFFFD' : from[i];
                });
        return text;
    }

    private static bool Misleading(char c) =>
        char.IsControl(c) || c is '\u061C' or '\u200E' or '\u200F'
            or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');
}
