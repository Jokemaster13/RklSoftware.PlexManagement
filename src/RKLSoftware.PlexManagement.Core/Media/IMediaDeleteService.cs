using RKLSoftware.PlexManagement.Core.Dto;

namespace RKLSoftware.PlexManagement.Core.Media;

public interface IMediaDeleteService
{
    Task<DeleteMediaResult> DeleteAsync(
        DeleteMediaRequest? request,
        string ratingKey,
        string userName,
        string fullName,
        string? clientIp,
        CancellationToken ct);

    Task<EmptyTrashResult> EmptyTrashAsync(
        EmptyTrashRequest? request,
        string sectionKey,
        string userName,
        string fullName,
        string? clientIp,
        CancellationToken ct);
}
