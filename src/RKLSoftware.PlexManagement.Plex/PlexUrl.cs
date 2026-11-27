namespace RKLSoftware.PlexManagement.Plex;

public static class PlexUrl
{
    public static Uri EnsureTrailingSlash(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var text = uri.ToString();
        return text.EndsWith('/') ? uri : new Uri(text + "/", UriKind.Absolute);
    }
}
