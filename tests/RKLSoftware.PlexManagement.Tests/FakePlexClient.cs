using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class FakePlexClient : IPlexClient
{
    public PlexIdentity Identity { get; set; } = new() { MachineIdentifier = "m1", Version = "1.40.0" };

    public PlexServerInfo ServerInfo { get; set; } = new()
    {
        MachineIdentifier = "m1",
        Version = "1.40.0",
        FriendlyName = "Living Room",
        AllowMediaDeletion = true
    };

    public IReadOnlyList<PlexSection> Sections { get; set; } =
    [
        new() { Key = "1", Title = "Movies", Type = "movie" },
        new() { Key = "2", Title = "TV", Type = "show" },
        new() { Key = "3", Title = "Music", Type = "artist" }
    ];

    public PlexPagedResult<PlexMetadataSummary> SectionItems { get; set; } = new()
    {
        Total = 2,
        Start = 0,
        Size = 2,
        Items =
        [
            new() { RatingKey = "1416", Title = "Dune", Year = 2021, DurationMs = 9_300_000, Type = "movie" },
            new() { RatingKey = "7", Title = "Heat", Year = 1995, DurationMs = 10_200_000, Type = "movie" }
        ]
    };

    public PlexPagedResult<PlexMetadataSummary> ShowItems { get; set; } = new()
    {
        Total = 1,
        Start = 0,
        Size = 1,
        Items =
        [
            new() { RatingKey = "5", Title = "The Wire", Year = 2002, LeafCount = 60, Type = "show" }
        ]
    };

    public PlexPagedResult<PlexMetadataSummary> Children { get; set; } = new()
    {
        Total = 2,
        Start = 0,
        Size = 2,
        Items =
        [
            new()
            {
                RatingKey = "12", Title = "Season 1", Index = 1, LeafCount = 13, Type = "season",
                ParentRatingKey = "5", ParentTitle = "The Wire"
            },
            new()
            {
                RatingKey = "13", Title = "Season 2", Index = 2, LeafCount = 12, Type = "season",
                ParentRatingKey = "5", ParentTitle = "The Wire"
            }
        ]
    };

    public Dictionary<string, PlexPagedResult<PlexMetadataSummary>> ChildrenByKey { get; } = new()
    {
        ["12"] = new()
        {
            Total = 2,
            Start = 0,
            Size = 2,
            Items =
            [
                new()
                {
                    RatingKey = "101", Title = "The Target", Index = 1, DurationMs = 3_600_000, Type = "episode",
                    ParentRatingKey = "12", ParentTitle = "Season 1",
                    GrandparentRatingKey = "5", GrandparentTitle = "The Wire"
                },
                new()
                {
                    RatingKey = "102", Title = "The Detail", Index = 2, DurationMs = 3_540_000, Type = "episode",
                    ParentRatingKey = "12", ParentTitle = "Season 1",
                    GrandparentRatingKey = "5", GrandparentTitle = "The Wire"
                }
            ]
        }
    };

    public Dictionary<string, PlexMetadataDetail> MetadataByKey { get; } = new()
    {
        ["1416"] = Dune(),
        ["5"] = new()
        {
            RatingKey = "5", Title = "The Wire", Year = 2002, Type = "show",
            LeafCount = 60, ChildCount = 5, LibrarySectionId = 2, LibrarySectionTitle = "TV",
            Thumb = "/library/metadata/5/thumb",
            Summary = "Baltimore drug scene, seen through the eyes of drug dealers and law enforcement.",
            ContentRating = "TV-MA",
            Genre = [new() { Tag = "Crime" }, new() { Tag = "Drama" }]
        },
        ["12"] = new()
        {
            RatingKey = "12", Title = "Season 1", Type = "season", Index = 1, LeafCount = 13,
            ParentRatingKey = "5", ParentTitle = "The Wire",
            LibrarySectionId = 2, LibrarySectionTitle = "TV"
        },
        ["101"] = Episode()
    };

    public byte[] ThumbBytes { get; set; } = [0xFF, 0xD8, 0xFF];

    public Exception? IdentityError { get; set; }
    public Exception? ServerInfoError { get; set; }
    public Exception? SectionsError { get; set; }
    public Exception? SectionItemsError { get; set; }
    public Exception? RecentlyAddedError { get; set; }
    public Exception? SessionsError { get; set; }
    public Exception? ActivitiesError { get; set; }
    public Exception? ChildrenError { get; set; }
    public Exception? MetadataError { get; set; }
    public Exception? ThumbError { get; set; }
    public Exception? DeleteError { get; set; }
    public Exception? RefreshError { get; set; }
    public Exception? EmptyTrashError { get; set; }

    public int DeleteMetadataCount { get; private set; }
    public int DeleteMediaCount { get; private set; }
    public int RefreshSectionCount { get; private set; }
    public int EmptyTrashCount { get; private set; }
    public string? LastDeleteMetadataKey { get; private set; }
    public (string RatingKey, string MediaId)? LastDeleteMedia { get; private set; }
    public string? LastRefreshKey { get; private set; }
    public string? LastEmptyTrashKey { get; private set; }

    public void ResetMutations()
    {
        DeleteMetadataCount = 0;
        DeleteMediaCount = 0;
        RefreshSectionCount = 0;
        EmptyTrashCount = 0;
        LastDeleteMetadataKey = null;
        LastDeleteMedia = null;
        LastRefreshKey = null;
        LastEmptyTrashKey = null;
        LastMetadataKey = null;
        DeleteError = null;
        RefreshError = null;
        EmptyTrashError = null;
    }

    public (string SectionKey, PlexLibraryType Type, int Start, int Size, string? TitleQuery)? LastSectionItems { get; private set; }
    public (PlexLibraryType Type, int Start, int Size, string? SectionKey)? LastRecentlyAdded { get; private set; }
    public IReadOnlyList<PlexSessionItem> Sessions { get; set; } = [];
    public IReadOnlyList<PlexActivityItem> Activities { get; set; } = [];
    public PlexPagedResult<PlexMetadataSummary> RecentlyAddedMovies { get; set; } = new()
    {
        Total = 2,
        Start = 0,
        Size = 2,
        Items =
        [
            new() { RatingKey = "1416", Title = "Dune", Year = 2021, DurationMs = 9_300_000, Type = "movie" },
            new() { RatingKey = "7", Title = "Heat", Year = 1995, DurationMs = 10_200_000, Type = "movie" }
        ]
    };
    public PlexPagedResult<PlexMetadataSummary> RecentlyAddedShows { get; set; } = new()
    {
        Total = 1,
        Start = 0,
        Size = 1,
        Items =
        [
            new() { RatingKey = "5", Title = "The Wire", Year = 2002, LeafCount = 60, Type = "show" }
        ]
    };
    public (string RatingKey, int Start, int Size)? LastChildren { get; private set; }
    public string? LastMetadataKey { get; private set; }
    public string? LastThumbKey { get; private set; }

    public Task<PlexIdentity> GetIdentityAsync(CancellationToken ct)
        => IdentityError is null ? Task.FromResult(Identity) : Task.FromException<PlexIdentity>(IdentityError);

    public Task<PlexServerInfo> GetServerInfoAsync(CancellationToken ct)
        => ServerInfoError is null ? Task.FromResult(ServerInfo) : Task.FromException<PlexServerInfo>(ServerInfoError);

    public Task<IReadOnlyList<PlexSection>> GetSectionsAsync(CancellationToken ct)
        => SectionsError is null
            ? Task.FromResult(Sections)
            : Task.FromException<IReadOnlyList<PlexSection>>(SectionsError);

    public Task<PlexPagedResult<PlexMetadataSummary>> GetSectionItemsAsync(
        string sectionKey, PlexLibraryType type, int start, int size, string? titleQuery, CancellationToken ct)
    {
        LastSectionItems = (sectionKey, type, start, size, titleQuery);
        if (SectionItemsError is not null)
        {
            return Task.FromException<PlexPagedResult<PlexMetadataSummary>>(SectionItemsError);
        }

        return Task.FromResult(type == PlexLibraryType.Show ? ShowItems : SectionItems);
    }

    public Task<PlexPagedResult<PlexMetadataSummary>> GetRecentlyAddedAsync(
        PlexLibraryType type, int start, int size, CancellationToken ct, string? sectionKey = null)
    {
        LastRecentlyAdded = (type, start, size, sectionKey);
        if (RecentlyAddedError is not null)
        {
            return Task.FromException<PlexPagedResult<PlexMetadataSummary>>(RecentlyAddedError);
        }

        return Task.FromResult(type == PlexLibraryType.Show ? RecentlyAddedShows : RecentlyAddedMovies);
    }

    public Task<IReadOnlyList<PlexSessionItem>> GetSessionsAsync(CancellationToken ct)
        => SessionsError is null
            ? Task.FromResult(Sessions)
            : Task.FromException<IReadOnlyList<PlexSessionItem>>(SessionsError);

    public Task<IReadOnlyList<PlexActivityItem>> GetActivitiesAsync(CancellationToken ct)
        => ActivitiesError is null
            ? Task.FromResult(Activities)
            : Task.FromException<IReadOnlyList<PlexActivityItem>>(ActivitiesError);

    public Task<PlexPagedResult<PlexMetadataSummary>> GetChildrenAsync(
        string ratingKey, int start, int size, CancellationToken ct)
    {
        LastChildren = (ratingKey, start, size);
        if (ChildrenError is not null)
        {
            return Task.FromException<PlexPagedResult<PlexMetadataSummary>>(ChildrenError);
        }

        if (ChildrenByKey.TryGetValue(ratingKey, out var page))
        {
            return Task.FromResult(page);
        }

        return Task.FromResult(Children);
    }

    public Task<PlexMetadataDetail> GetMetadataAsync(string ratingKey, CancellationToken ct)
    {
        LastMetadataKey = ratingKey;
        if (MetadataError is not null)
        {
            return Task.FromException<PlexMetadataDetail>(MetadataError);
        }

        if (MetadataByKey.TryGetValue(ratingKey, out var item))
        {
            return Task.FromResult(item);
        }

        return Task.FromException<PlexMetadataDetail>(
            new PlexClientException(PlexClientErrorKind.NotFound, "Plex item was not found."));
    }

    public Task DeleteMetadataAsync(string ratingKey, CancellationToken ct)
    {
        LastDeleteMetadataKey = ratingKey;
        DeleteMetadataCount++;
        return DeleteError is null ? Task.CompletedTask : Task.FromException(DeleteError);
    }

    public Task DeleteMediaAsync(string ratingKey, string mediaId, CancellationToken ct)
    {
        LastDeleteMedia = (ratingKey, mediaId);
        DeleteMediaCount++;
        return DeleteError is null ? Task.CompletedTask : Task.FromException(DeleteError);
    }

    public Task RefreshSectionAsync(string sectionKey, CancellationToken ct)
    {
        LastRefreshKey = sectionKey;
        RefreshSectionCount++;
        return RefreshError is null ? Task.CompletedTask : Task.FromException(RefreshError);
    }

    public Task EmptyTrashAsync(string sectionKey, CancellationToken ct)
    {
        LastEmptyTrashKey = sectionKey;
        EmptyTrashCount++;
        return EmptyTrashError is null ? Task.CompletedTask : Task.FromException(EmptyTrashError);
    }

    public async Task<PlexThumbStream> GetThumbAsync(string ratingKey, CancellationToken ct)
    {
        LastThumbKey = ratingKey;
        if (ThumbError is not null)
        {
            throw ThumbError;
        }

        var item = await GetMetadataAsync(ratingKey, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(item.Thumb))
        {
            throw new PlexClientException(PlexClientErrorKind.NotFound, "Plex item has no thumb.");
        }

        return new PlexThumbStream { Bytes = ThumbBytes, ContentType = "image/jpeg" };
    }

    private static PlexMetadataDetail Dune()
        => new()
        {
            RatingKey = "1416",
            Title = "Dune",
            Year = 2021,
            Type = "movie",
            Guid = "plex://movie/dune",
            DurationMs = 9_300_000,
            LibrarySectionId = 1,
            LibrarySectionTitle = "Movies",
            Thumb = "/library/metadata/1416/thumb",
            Summary = "A mythic and emotionally charged hero's journey, Dune tells the story of Paul Atreides, a brilliant and gifted young man born into a great destiny beyond his understanding.",
            ContentRating = "PG-13",
            Studio = "Legendary Pictures",
            Director = [new() { Tag = "Denis Villeneuve" }],
            Genre = [new() { Tag = "Sci-Fi" }, new() { Tag = "Adventure" }, new() { Tag = "Drama" }],
            Role =
            [
                new() { Tag = "Timothée Chalamet" },
                new() { Tag = "Rebecca Ferguson" },
                new() { Tag = "Oscar Isaac" }
            ],
            Media =
            [
                new()
                {
                    Id = "9",
                    Container = "mkv",
                    VideoCodec = "hevc",
                    VideoProfile = "main 10",
                    VideoFrameRate = "24p",
                    AudioCodec = "eac3",
                    AudioChannels = 6,
                    Width = 1920,
                    Height = 800,
                    VideoResolution = "1080",
                    Bitrate = 8000,
                    DurationMs = 9_300_000,
                    Part =
                    [
                        new()
                        {
                            Id = "11",
                            File = @"M:\Movies\Dune (2021)\Dune.mkv",
                            Size = 2_147_483_648,
                            Container = "mkv",
                            Stream =
                            [
                                new()
                                {
                                    Id = "20", StreamType = 1, Codec = "hevc", Profile = "main 10",
                                    DisplayTitle = "4K HEVC", Width = 1920, Height = 800, Bitrate = 8000,
                                    Selected = true
                                },
                                new()
                                {
                                    Id = "21", StreamType = 2, Codec = "eac3", Language = "eng",
                                    DisplayTitle = "English", Channels = 6, Bitrate = 640, Selected = true
                                },
                                new()
                                {
                                    Id = "22", StreamType = 3, Codec = "srt", Language = "eng",
                                    DisplayTitle = "English (SRT)", Selected = true
                                }
                            ]
                        }
                    ]
                }
            ]
        };

    private static PlexMetadataDetail Episode()
        => new()
        {
            RatingKey = "101",
            Title = "The Target",
            Type = "episode",
            Index = 1,
            ParentIndex = 1,
            ParentRatingKey = "12",
            ParentTitle = "Season 1",
            GrandparentRatingKey = "5",
            GrandparentTitle = "The Wire",
            DurationMs = 3_600_000,
            LibrarySectionId = 2,
            LibrarySectionTitle = "TV",
            Thumb = "/library/metadata/101/thumb",
            Media =
            [
                new()
                {
                    Id = "30",
                    Container = "mkv",
                    VideoCodec = "h264",
                    Width = 1280,
                    Height = 720,
                    VideoResolution = "720",
                    Part =
                    [
                        new()
                        {
                            Id = "31",
                            File = @"M:\TV\The Wire\S01E01.mkv",
                            Size = 1_073_741_824,
                            Container = "mkv"
                        }
                    ]
                }
            ]
        };
}
