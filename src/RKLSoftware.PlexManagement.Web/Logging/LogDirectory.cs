namespace RKLSoftware.PlexManagement.Web.Logging;

public static class LogDirectory
{
    public static string Resolve(string contentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        var preferred = Path.Combine(contentRoot, "logs");
        if (TryEnsureWritable(preferred))
        {
            return preferred;
        }

        var fallback = Path.Combine(Path.GetTempPath(), "plexmgmt-logs");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    private static bool TryEnsureWritable(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, $".write-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
