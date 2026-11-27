using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Core.Media;

public static class MediaDetailMapper
{
    public static MediaDetailDto Map(PlexMetadataDetail item, bool allowMediaDeletion, bool enableDelete)
    {
        ArgumentNullException.ThrowIfNull(item);
        var type = item.Type ?? "";
        var leaf = Is(type, "movie") || Is(type, "episode");
        var episode = Is(type, "episode");
        var season = Is(type, "season");
        var show = Is(type, "show");
        var deletable = leaf || season || show;
        return new MediaDetailDto
        {
            RatingKey = item.RatingKey ?? "",
            Type = type,
            Title = item.Title?.Trim() ?? "",
            Year = item.Year,
            ConfirmationDisplay = MediaDisplay.Confirmation(item),
            LibraryTitle = item.LibrarySectionTitle,
            LibrarySectionId = item.LibrarySectionId,
            Guid = item.Guid,
            Duration = MediaDisplay.FormatDuration(item.DurationMs),
            DurationLabel = MediaDisplay.FormatDurationLong(item.DurationMs),
            Summary = string.IsNullOrWhiteSpace(item.Summary) ? null : item.Summary.Trim(),
            ContentRating = string.IsNullOrWhiteSpace(item.ContentRating) ? null : item.ContentRating.Trim(),
            Studio = string.IsNullOrWhiteSpace(item.Studio) ? null : item.Studio.Trim(),
            Directors = Tags(item.Director),
            Genres = Tags(item.Genre),
            Cast = Tags(item.Role),
            VideoSummary = leaf ? VideoSummary(item.Media) : null,
            AudioSummary = leaf ? StreamTitle(item.Media, 2) : null,
            SubtitleSummary = leaf ? StreamTitle(item.Media, 3) : null,
            ShowTitle = episode ? item.GrandparentTitle : season ? item.ParentTitle : null,
            SeasonTitle = episode ? item.ParentTitle : season ? item.Title : null,
            SeasonIndex = episode ? item.ParentIndex : season ? item.Index : null,
            EpisodeIndex = episode ? item.Index : null,
            ChildCount = item.ChildCount,
            EpisodeCount = item.LeafCount,
            ParentRatingKey = item.ParentRatingKey,
            GrandparentRatingKey = item.GrandparentRatingKey,
            CanDelete = enableDelete && deletable,
            AllowMediaDeletion = allowMediaDeletion,
            Versions = leaf ? MapVersions(item.Media) : []
        };
    }

    private static List<MediaVersionDto> MapVersions(List<PlexMedia>? media)
    {
        if (media is null || media.Count == 0)
        {
            return [];
        }

        return media.Select(version => new MediaVersionDto
        {
            MediaId = version.Id ?? "",
            Container = version.Container,
            VideoCodec = version.VideoCodec,
            VideoProfile = version.VideoProfile,
            VideoFrameRate = version.VideoFrameRate,
            AudioCodec = version.AudioCodec,
            Resolution = FormatResolution(version),
            Width = version.Width,
            Height = version.Height,
            AudioChannels = version.AudioChannels,
            Bitrate = version.Bitrate,
            Duration = MediaDisplay.FormatDuration(version.DurationMs),
            Parts = (version.Part ?? []).Select(MapPart).ToList()
        }).ToList();
    }

    private static MediaPartDto MapPart(PlexPart part)
        => new()
        {
            PartId = part.Id ?? "",
            FilePath = part.File,
            SizeBytes = part.Size,
            SizeDisplay = MediaDisplay.FormatSize(part.Size),
            Container = part.Container,
            Streams = (part.Stream ?? []).Select(MapStream).ToList()
        };

    private static MediaStreamDto MapStream(PlexStream stream)
        => new()
        {
            StreamId = stream.Id,
            StreamType = stream.StreamType,
            StreamTypeName = stream.StreamType switch
            {
                1 => "Video",
                2 => "Audio",
                3 => "Subtitle",
                _ => $"Type {stream.StreamType}"
            },
            Codec = stream.Codec,
            Profile = stream.Profile,
            Language = stream.Language ?? stream.LanguageCode,
            DisplayTitle = stream.DisplayTitle,
            Width = stream.Width,
            Height = stream.Height,
            Channels = stream.Channels,
            Bitrate = stream.Bitrate,
            Selected = stream.Selected
        };

    private static string? FormatResolution(PlexMedia version)
    {
        if (version.Width is > 0 && version.Height is > 0)
        {
            var box = $"{version.Width}×{version.Height}";
            return string.IsNullOrWhiteSpace(version.VideoResolution)
                ? box
                : $"{box} ({version.VideoResolution})";
        }

        return string.IsNullOrWhiteSpace(version.VideoResolution) ? null : version.VideoResolution;
    }

    private static List<string> Tags(IEnumerable<PlexTag>? tags)
    {
        if (tags is null)
        {
            return [];
        }

        return tags
            .Select(tag => tag.Tag?.Trim())
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Select(tag => tag!)
            .ToList();
    }

    private static string? VideoSummary(List<PlexMedia>? media)
    {
        var version = media?.FirstOrDefault();
        if (version is null)
        {
            return null;
        }

        var codec = PrettyCodec(version.VideoCodec);
        var resolution = version.VideoResolution?.Trim();
        if (!string.IsNullOrEmpty(resolution))
        {
            var label = ResolutionLabel(resolution);
            return string.IsNullOrEmpty(codec) ? label : $"{label} ({codec})";
        }

        return StreamTitle(media, 1);
    }

    private static string? StreamTitle(List<PlexMedia>? media, int streamType)
    {
        var streams = media?
            .SelectMany(version => version.Part ?? [])
            .SelectMany(part => part.Stream ?? [])
            .Where(stream => stream.StreamType == streamType)
            .ToList();
        if (streams is null || streams.Count == 0)
        {
            return null;
        }

        var selected = streams.FirstOrDefault(stream => stream.Selected) ?? streams[0];
        return string.IsNullOrWhiteSpace(selected.DisplayTitle) ? selected.Language : selected.DisplayTitle;
    }

    private static string ResolutionLabel(string resolution)
    {
        if (resolution.Equals("4k", StringComparison.OrdinalIgnoreCase)
            || resolution.Equals("2160", StringComparison.OrdinalIgnoreCase))
        {
            return "4K";
        }

        if (resolution.EndsWith("p", StringComparison.OrdinalIgnoreCase)
            || resolution.EndsWith("K", StringComparison.OrdinalIgnoreCase))
        {
            return resolution;
        }

        return $"{resolution}p";
    }

    private static string? PrettyCodec(string? codec)
        => codec?.Trim().ToLowerInvariant() switch
        {
            null or "" => null,
            "h264" or "avc" => "H.264",
            "hevc" or "h265" => "HEVC",
            "mpeg4" => "MPEG-4",
            "mpeg2video" => "MPEG-2",
            "vp9" => "VP9",
            "av1" => "AV1",
            var other => other.ToUpperInvariant()
        };

    private static bool Is(string type, string expected)
        => string.Equals(type, expected, StringComparison.OrdinalIgnoreCase);
}
