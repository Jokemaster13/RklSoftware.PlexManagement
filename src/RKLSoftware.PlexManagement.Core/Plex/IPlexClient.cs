namespace RKLSoftware.PlexManagement.Core.Plex;

public interface IPlexClient
{
    Task<PlexIdentity> GetIdentityAsync(CancellationToken ct);
    Task<PlexServerInfo> GetServerInfoAsync(CancellationToken ct);
    Task<IReadOnlyList<PlexSection>> GetSectionsAsync(CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetSectionItemsAsync(
        string sectionKey, PlexLibraryType type, int start, int size, string? titleQuery, CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetRecentlyAddedAsync(
        PlexLibraryType type, int start, int size, CancellationToken ct, string? sectionKey = null);
    Task<IReadOnlyList<PlexSessionItem>> GetSessionsAsync(CancellationToken ct);
    Task<IReadOnlyList<PlexActivityItem>> GetActivitiesAsync(CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetChildrenAsync(
        string ratingKey, int start, int size, CancellationToken ct);
    Task<PlexMetadataDetail> GetMetadataAsync(string ratingKey, CancellationToken ct);
    Task DeleteMetadataAsync(string ratingKey, CancellationToken ct);
    Task DeleteMediaAsync(string ratingKey, string mediaId, CancellationToken ct);
    Task RefreshSectionAsync(string sectionKey, CancellationToken ct);
    Task EmptyTrashAsync(string sectionKey, CancellationToken ct);
    Task<PlexThumbStream> GetThumbAsync(string ratingKey, CancellationToken ct);
}
