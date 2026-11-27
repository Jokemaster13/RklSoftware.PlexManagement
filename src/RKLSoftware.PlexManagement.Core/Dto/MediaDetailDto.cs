namespace RKLSoftware.PlexManagement.Core.Dto;

public sealed class MediaDetailDto
{
    public string RatingKey { get; set; } = "";
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public string ConfirmationDisplay { get; set; } = "";
    public string? LibraryTitle { get; set; }
    public int? LibrarySectionId { get; set; }
    public string? Guid { get; set; }
    public string? Duration { get; set; }
    public string? DurationLabel { get; set; }
    public string? Summary { get; set; }
    public string? ContentRating { get; set; }
    public string? Studio { get; set; }
    public IList<string> Directors { get; set; } = [];
    public IList<string> Genres { get; set; } = [];
    public IList<string> Cast { get; set; } = [];
    public string? VideoSummary { get; set; }
    public string? AudioSummary { get; set; }
    public string? SubtitleSummary { get; set; }
    public string? ShowTitle { get; set; }
    public string? SeasonTitle { get; set; }
    public int? SeasonIndex { get; set; }
    public int? EpisodeIndex { get; set; }
    public int? ChildCount { get; set; }
    public int? EpisodeCount { get; set; }
    public string? ParentRatingKey { get; set; }
    public string? GrandparentRatingKey { get; set; }
    public bool CanDelete { get; set; }
    public bool AllowMediaDeletion { get; set; }
    public IList<MediaVersionDto> Versions { get; set; } = [];
}

public sealed class MediaVersionDto
{
    public string MediaId { get; set; } = "";
    public string? Container { get; set; }
    public string? VideoCodec { get; set; }
    public string? VideoProfile { get; set; }
    public string? VideoFrameRate { get; set; }
    public string? AudioCodec { get; set; }
    public string? Resolution { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? AudioChannels { get; set; }
    public long? Bitrate { get; set; }
    public string? Duration { get; set; }
    public IList<MediaPartDto> Parts { get; set; } = [];
}

public sealed class MediaPartDto
{
    public string PartId { get; set; } = "";
    public string? FilePath { get; set; }
    public long? SizeBytes { get; set; }
    public string? SizeDisplay { get; set; }
    public string? Container { get; set; }
    public IList<MediaStreamDto> Streams { get; set; } = [];
}

public sealed class MediaStreamDto
{
    public string? StreamId { get; set; }
    public int StreamType { get; set; }
    public string? StreamTypeName { get; set; }
    public string? Codec { get; set; }
    public string? Profile { get; set; }
    public string? Language { get; set; }
    public string? DisplayTitle { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? Channels { get; set; }
    public int? Bitrate { get; set; }
    public bool Selected { get; set; }
}
