using System.Globalization;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Core.Media;

public static class MediaDisplay
{
    public static string Confirmation(PlexMetadataSummary item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.Equals(item.Type, "episode", StringComparison.OrdinalIgnoreCase))
        {
            return EpisodeConfirmation(item.GrandparentTitle, item.ParentIndex, item.Index, item.Title);
        }

        return MovieConfirmation(item.Title, item.Year);
    }

    public static string MovieConfirmation(string? title, int? year)
    {
        var trimmed = title?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "";
        }

        return year is > 0 ? $"{trimmed} ({year})" : trimmed;
    }

    public static string EpisodeConfirmation(string? showTitle, int? seasonIndex, int? episodeIndex, string? title)
    {
        var parts = new List<string>(3);
        var show = showTitle?.Trim() ?? "";
        if (show.Length > 0)
        {
            parts.Add(show);
        }

        if (seasonIndex is > 0 && episodeIndex is > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"S{seasonIndex.Value:00}E{episodeIndex.Value:00}"));
        }
        else if (seasonIndex is > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"S{seasonIndex.Value:00}"));
        }
        else if (episodeIndex is > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"E{episodeIndex.Value:00}"));
        }

        var episodeTitle = title?.Trim() ?? "";
        if (episodeTitle.Length > 0)
        {
            parts.Add(episodeTitle);
        }

        return string.Join(" - ", parts);
    }

    public static string? FormatDuration(long? durationMs)
    {
        if (durationMs is null or < 0)
        {
            return null;
        }

        var value = TimeSpan.FromMilliseconds(durationMs.Value);
        if (value.TotalHours >= 1)
        {
            return $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}";
        }

        return $"{value.Minutes}:{value.Seconds:00}";
    }

    public static string? FormatDurationLong(long? durationMs)
    {
        if (durationMs is null or < 0)
        {
            return null;
        }

        var value = TimeSpan.FromMilliseconds(durationMs.Value);
        var hours = (int)value.TotalHours;
        var minutes = value.Minutes;
        if (hours > 0 && minutes > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{hours}hr {minutes}min");
        }

        if (hours > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{hours}hr");
        }

        if (minutes > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes}min");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{value.Seconds}s");
    }

    public static string? FormatSize(long? bytes)
    {
        if (bytes is null or < 0)
        {
            return null;
        }

        var gib = bytes.Value / 1_073_741_824d;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{bytes.Value:N0} bytes ({gib:0.##} GiB)");
    }
}
