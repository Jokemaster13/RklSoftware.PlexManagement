using System.Text.RegularExpressions;

namespace RKLSoftware.PlexManagement.Plex;

public static partial class PlexLogRedactor
{
    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? "";
        }

        var redacted = TokenHeaderRegex().Replace(value, "${prefix}***");
        redacted = QueryTokenRegex().Replace(redacted, "${prefix}***");
        return EnvTokenRegex().Replace(redacted, "${prefix}***");
    }

    [GeneratedRegex(@"(?i)(?<prefix>X-Plex-Token\s*[=:]\s*)[^\s&""]+")]
    private static partial Regex TokenHeaderRegex();

    [GeneratedRegex(@"(?i)(?<prefix>(?:\?|&)?Token=)[^&\s""]+")]
    private static partial Regex QueryTokenRegex();

    [GeneratedRegex(@"(?i)(?<prefix>\bPlex__Token\s*[=:]\s*)[^\s&""]+")]
    private static partial Regex EnvTokenRegex();
}
