using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Services.Media;

public sealed class MediaDeleteService : IMediaDeleteService
{
    private readonly IPlexClient _plex;
    private readonly IAuditStore _audit;
    private readonly FeatureOptions _features;

    public MediaDeleteService(
        IPlexClient plex,
        IAuditStore audit,
        IOptions<FeatureOptions> features)
    {
        _plex = plex ?? throw new ArgumentNullException(nameof(plex));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        ArgumentNullException.ThrowIfNull(features);
        _features = features.Value;
    }

    public async Task<DeleteMediaResult> DeleteAsync(
        DeleteMediaRequest? request,
        string ratingKey,
        string userName,
        string fullName,
        string? clientIp,
        CancellationToken ct)
    {
        userName ??= "";
        fullName ??= "";
        ratingKey ??= "";
        var entry = new DeleteAuditEntry
        {
            Username = userName,
            FullName = fullName,
            ClientIp = clientIp,
            RatingKey = ratingKey,
            Reason = TruncateReason(request?.Reason)
        };

        Exception? failure = null;
        DeleteMediaResult? result = null;
        try
        {
            result = await DeleteCoreAsync(request, ratingKey, entry, ct).ConfigureAwait(false);
            entry.Success = true;
            return result;
        }
        catch (Exception ex)
        {
            failure = ex;
            entry.Success = false;
            ApplyFailure(entry, ex);
            throw;
        }
        finally
        {
            if (result is not null || failure is not null)
            {
                try
                {
                    await _audit.AppendAsync(entry, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Delete already happened or failed; do not hide the original outcome.
                }
            }
        }
    }

    private async Task<DeleteMediaResult> DeleteCoreAsync(
        DeleteMediaRequest? request,
        string ratingKey,
        DeleteAuditEntry entry,
        CancellationToken ct)
    {
        if (request is null)
        {
            throw MediaDeleteException.InvalidBody();
        }

        entry.Action = nameof(DeleteMode.MediaAndMetadata);

        if (!_features.EnableDelete)
        {
            throw MediaDeleteException.DeleteDisabled();
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ratingKey);

        var item = await _plex.GetMetadataAsync(ratingKey, ct).ConfigureAwait(false);
        FillFromItem(entry, item);

        if (!IsDeletable(item.Type))
        {
            throw MediaDeleteException.TypeNotDeletable();
        }

        await _plex.DeleteMetadataAsync(ratingKey, ct).ConfigureAwait(false);
        return DeleteMediaResult.Succeeded(DeleteMode.MediaAndMetadata, ratingKey);
    }

    public async Task<EmptyTrashResult> EmptyTrashAsync(
        EmptyTrashRequest? request,
        string sectionKey,
        string userName,
        string fullName,
        string? clientIp,
        CancellationToken ct)
    {
        userName ??= "";
        fullName ??= "";
        sectionKey ??= "";
        var entry = new DeleteAuditEntry
        {
            Username = userName,
            FullName = fullName,
            ClientIp = clientIp,
            RatingKey = sectionKey,
            Action = "EmptyTrash",
            Reason = TruncateReason(request?.Reason)
        };

        Exception? failure = null;
        EmptyTrashResult? result = null;
        try
        {
            result = await EmptyTrashCoreAsync(request, sectionKey, entry, ct).ConfigureAwait(false);
            entry.Success = true;
            return result;
        }
        catch (Exception ex)
        {
            failure = ex;
            entry.Success = false;
            ApplyFailure(entry, ex);
            throw;
        }
        finally
        {
            if (result is not null || failure is not null)
            {
                try
                {
                    await _audit.AppendAsync(entry, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Empty trash already happened or failed; do not hide the original outcome.
                }
            }
        }
    }

    private async Task<EmptyTrashResult> EmptyTrashCoreAsync(
        EmptyTrashRequest? request,
        string sectionKey,
        DeleteAuditEntry entry,
        CancellationToken ct)
    {
        if (request is null)
        {
            throw MediaDeleteException.InvalidBody();
        }

        if (!_features.EnableDelete)
        {
            throw MediaDeleteException.DeleteDisabled();
        }

        if (string.IsNullOrWhiteSpace(sectionKey))
        {
            throw MediaDeleteException.SectionNotFound();
        }

        var sections = await _plex.GetSectionsAsync(ct).ConfigureAwait(false);
        var section = sections.FirstOrDefault(s =>
            string.Equals(s.Key, sectionKey, StringComparison.Ordinal)
            && IsMovieOrShow(s.Type));
        if (section is null)
        {
            throw MediaDeleteException.SectionNotFound();
        }

        entry.Title = section.Title ?? "";
        entry.MediaType = section.Type ?? "";
        entry.LibrarySectionId = section.Key;

        if (string.IsNullOrWhiteSpace(request.ConfirmationTitle)
            || !string.Equals(
                (section.Title ?? "").Trim(),
                request.ConfirmationTitle.Trim(),
                StringComparison.OrdinalIgnoreCase))
        {
            throw MediaDeleteException.ConfirmationMismatch();
        }

        var refreshed = false;
        if (request.RefreshFirst)
        {
            try
            {
                await _plex.RefreshSectionAsync(sectionKey, ct).ConfigureAwait(false);
                refreshed = true;
            }
            catch (Exception)
            {
                // Scan kickoff is best-effort; empty trash still proceeds.
            }
        }

        await _plex.EmptyTrashAsync(sectionKey, ct).ConfigureAwait(false);
        return EmptyTrashResult.Succeeded(sectionKey, refreshed);
    }

    private static bool IsMovieOrShow(string? type)
        => string.Equals(type, "movie", StringComparison.OrdinalIgnoreCase)
           || string.Equals(type, "show", StringComparison.OrdinalIgnoreCase);

    private static void FillFromItem(DeleteAuditEntry entry, PlexMetadataDetail item)
    {
        entry.Title = MediaDisplay.Confirmation(item);
        entry.MediaType = item.Type ?? "";
        entry.LibrarySectionId = item.LibrarySectionId?.ToString();
        entry.FilePaths = FilePaths(item);
        if (string.IsNullOrEmpty(entry.RatingKey))
        {
            entry.RatingKey = item.RatingKey ?? "";
        }
    }

    private static List<string> FilePaths(PlexMetadataDetail item)
    {
        if (item.Media is null)
        {
            return [];
        }

        return item.Media
            .SelectMany(media => media.Part ?? [])
            .Select(part => part.File)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!)
            .ToList();
    }

    private static bool IsDeletable(string? type)
        => string.Equals(type, "movie", StringComparison.OrdinalIgnoreCase)
           || string.Equals(type, "episode", StringComparison.OrdinalIgnoreCase)
           || string.Equals(type, "season", StringComparison.OrdinalIgnoreCase)
           || string.Equals(type, "show", StringComparison.OrdinalIgnoreCase);

    private static string? TruncateReason(string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= 500 ? trimmed : trimmed[..500];
    }

    private static void ApplyFailure(DeleteAuditEntry entry, Exception ex)
    {
        switch (ex)
        {
            case MediaDeleteException delete:
                entry.ErrorMessage = delete.Error;
                break;
            case PlexClientException plex:
                entry.PlexStatusCode = plex.StatusCode;
                entry.ErrorMessage = plex.Kind switch
                {
                    PlexClientErrorKind.NotFound => "not_found",
                    PlexClientErrorKind.Unreachable => "plex_unreachable",
                    PlexClientErrorKind.Unauthorized => "token_rejected",
                    PlexClientErrorKind.DeleteFailed => "plex_delete_failed",
                    _ => "unexpected"
                };
                break;
            default:
                entry.ErrorMessage = "unexpected";
                break;
        }
    }
}
