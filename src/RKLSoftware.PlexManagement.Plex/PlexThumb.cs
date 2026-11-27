namespace RKLSoftware.PlexManagement.Plex;

public static class PlexThumb
{
    public static bool TryResolve(Uri baseAddress, string? thumb, out Uri target)
    {
        target = null!;
        if (baseAddress is null || string.IsNullOrWhiteSpace(thumb))
        {
            return false;
        }

        var value = thumb.Trim();
        if (value.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(value, UriKind.RelativeOrAbsolute, out var parsed))
        {
            return false;
        }

        var root = PlexUrl.EnsureTrailingSlash(baseAddress);
        try
        {
            target = parsed.IsAbsoluteUri ? parsed : new Uri(root, parsed);
        }
        catch (UriFormatException)
        {
            return false;
        }

        if (target.Scheme is not ("http" or "https"))
        {
            return false;
        }

        if (!string.Equals(target.Host, root.Host, StringComparison.OrdinalIgnoreCase)
            || target.Port != root.Port)
        {
            return false;
        }

        if (target.AbsolutePath.Contains("..", StringComparison.Ordinal)
            || !target.AbsolutePath.StartsWith("/library/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
