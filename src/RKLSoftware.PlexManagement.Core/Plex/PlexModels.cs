using System.Text.Json.Serialization;
using RKLSoftware.PlexManagement.Core.Json;

namespace RKLSoftware.PlexManagement.Core.Plex;

public sealed class PlexEnvelope<TContainer>
{
    [JsonPropertyName("MediaContainer")]
    public TContainer? MediaContainer { get; set; }
}

public sealed class PlexIdentityContainer
{
    [JsonPropertyName("machineIdentifier")] public string? MachineIdentifier { get; set; }
    [JsonPropertyName("version")] public string? Version { get; set; }
    [JsonPropertyName("claimed")] public bool Claimed { get; set; }
}

public sealed class PlexServerInfoContainer
{
    [JsonPropertyName("machineIdentifier")] public string? MachineIdentifier { get; set; }
    [JsonPropertyName("version")] public string? Version { get; set; }
    [JsonPropertyName("friendlyName")] public string? FriendlyName { get; set; }
    [JsonPropertyName("allowMediaDeletion")] public bool AllowMediaDeletion { get; set; }
    [JsonPropertyName("claimed")] public bool Claimed { get; set; }
}

public sealed class PlexSectionsContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("Directory")] public List<PlexSection>? Directory { get; set; }
}

public sealed class PlexSection
{
    [JsonPropertyName("key")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Key { get; set; }

    [JsonPropertyName("title")] public string? Title { get; set; }

    [JsonPropertyName("type")] public string? Type { get; set; }

    [JsonPropertyName("uuid")] public string? Uuid { get; set; }

    [JsonPropertyName("Location")] public List<PlexLocation>? Location { get; set; }
}

public sealed class PlexLocation
{
    [JsonPropertyName("path")] public string? Path { get; set; }
}

public sealed class PlexMetadataContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("totalSize")] public int TotalSize { get; set; }
    [JsonPropertyName("offset")] public int Offset { get; set; }
    [JsonPropertyName("librarySectionID")] public int? LibrarySectionId { get; set; }
    [JsonPropertyName("librarySectionTitle")] public string? LibrarySectionTitle { get; set; }
    [JsonPropertyName("Metadata")] public List<PlexMetadataDetail>? Metadata { get; set; }
}

public class PlexMetadataSummary
{
    [JsonPropertyName("ratingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? RatingKey { get; set; }

    [JsonPropertyName("key")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Key { get; set; }

    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("year")] public int? Year { get; set; }
    [JsonPropertyName("index")] public int? Index { get; set; }
    [JsonPropertyName("parentIndex")] public int? ParentIndex { get; set; }
    [JsonPropertyName("leafCount")] public int? LeafCount { get; set; }
    [JsonPropertyName("childCount")] public int? ChildCount { get; set; }
    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("librarySectionID")] public int? LibrarySectionId { get; set; }
    [JsonPropertyName("librarySectionTitle")] public string? LibrarySectionTitle { get; set; }
    [JsonPropertyName("thumb")] public string? Thumb { get; set; }

    [JsonPropertyName("parentRatingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? ParentRatingKey { get; set; }

    [JsonPropertyName("grandparentRatingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? GrandparentRatingKey { get; set; }

    [JsonPropertyName("parentTitle")] public string? ParentTitle { get; set; }
    [JsonPropertyName("grandparentTitle")] public string? GrandparentTitle { get; set; }
    [JsonPropertyName("addedAt")] public long? AddedAtUnix { get; set; }
}

public sealed class PlexMetadataDetail : PlexMetadataSummary
{
    [JsonPropertyName("guid")] public string? Guid { get; set; }
    [JsonPropertyName("summary")] public string? Summary { get; set; }
    [JsonPropertyName("contentRating")] public string? ContentRating { get; set; }
    [JsonPropertyName("studio")] public string? Studio { get; set; }
    [JsonPropertyName("art")] public string? Art { get; set; }
    [JsonPropertyName("Director")] public List<PlexTag>? Director { get; set; }
    [JsonPropertyName("Genre")] public List<PlexTag>? Genre { get; set; }
    [JsonPropertyName("Role")] public List<PlexTag>? Role { get; set; }
    [JsonPropertyName("Media")] public List<PlexMedia>? Media { get; set; }
}

public sealed class PlexTag
{
    [JsonPropertyName("tag")] public string? Tag { get; set; }
}

public sealed class PlexMedia
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("bitrate")] public int? Bitrate { get; set; }
    [JsonPropertyName("width")] public int? Width { get; set; }
    [JsonPropertyName("height")] public int? Height { get; set; }
    [JsonPropertyName("videoCodec")] public string? VideoCodec { get; set; }
    [JsonPropertyName("audioCodec")] public string? AudioCodec { get; set; }
    [JsonPropertyName("audioChannels")] public int? AudioChannels { get; set; }
    [JsonPropertyName("container")] public string? Container { get; set; }
    [JsonPropertyName("videoResolution")] public string? VideoResolution { get; set; }
    [JsonPropertyName("videoFrameRate")] public string? VideoFrameRate { get; set; }
    [JsonPropertyName("videoProfile")] public string? VideoProfile { get; set; }
    [JsonPropertyName("Part")] public List<PlexPart>? Part { get; set; }
}

public sealed class PlexPart
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("file")] public string? File { get; set; }
    [JsonPropertyName("size")] public long? Size { get; set; }
    [JsonPropertyName("container")] public string? Container { get; set; }
    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("key")] public string? Key { get; set; }
    [JsonPropertyName("Stream")] public List<PlexStream>? Stream { get; set; }
}

public sealed class PlexStream
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("streamType")] public int StreamType { get; set; }
    [JsonPropertyName("codec")] public string? Codec { get; set; }
    [JsonPropertyName("language")] public string? Language { get; set; }
    [JsonPropertyName("languageCode")] public string? LanguageCode { get; set; }
    [JsonPropertyName("displayTitle")] public string? DisplayTitle { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("profile")] public string? Profile { get; set; }
    [JsonPropertyName("width")] public int? Width { get; set; }
    [JsonPropertyName("height")] public int? Height { get; set; }
    [JsonPropertyName("channels")] public int? Channels { get; set; }
    [JsonPropertyName("bitrate")] public int? Bitrate { get; set; }
    [JsonPropertyName("selected")] public bool Selected { get; set; }
}

public sealed class PlexSessionsContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("Metadata")] public List<PlexSessionItem>? Metadata { get; set; }
}

public sealed class PlexSessionItem : PlexMetadataSummary
{
    [JsonPropertyName("sessionKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? SessionKey { get; set; }

    [JsonPropertyName("viewOffset")] public long? ViewOffsetMs { get; set; }

    [JsonPropertyName("User")] public PlexSessionUser? User { get; set; }
    [JsonPropertyName("Player")] public PlexSessionPlayer? Player { get; set; }
    [JsonPropertyName("Session")] public PlexSessionInfo? Session { get; set; }
    [JsonPropertyName("TranscodeSession")] public PlexTranscodeSession? TranscodeSession { get; set; }
}

public sealed class PlexSessionUser
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("title")] public string? Title { get; set; }
}

public sealed class PlexSessionPlayer
{
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("product")] public string? Product { get; set; }
    [JsonPropertyName("platform")] public string? Platform { get; set; }
    [JsonPropertyName("device")] public string? Device { get; set; }
    [JsonPropertyName("state")] public string? State { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
}

public sealed class PlexSessionInfo
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("location")] public string? Location { get; set; }
}

public sealed class PlexTranscodeSession
{
    [JsonPropertyName("videoDecision")] public string? VideoDecision { get; set; }
    [JsonPropertyName("audioDecision")] public string? AudioDecision { get; set; }
    [JsonPropertyName("progress")] public double? Progress { get; set; }
    [JsonPropertyName("throttled")] public bool Throttled { get; set; }
}

public sealed class PlexActivitiesContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("Activity")] public List<PlexActivityItem>? Activity { get; set; }
}

public sealed class PlexActivityItem
{
    [JsonPropertyName("uuid")] public string? Uuid { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("subtitle")] public string? Subtitle { get; set; }
    [JsonPropertyName("progress")] public int? Progress { get; set; }
}
