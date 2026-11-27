using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/metadata")]
public sealed class MetadataApiController : ControllerBase
{
    private readonly IPlexClient _plex;
    private readonly IMediaDeleteService _delete;
    private readonly FeatureOptions _features;

    public MetadataApiController(
        IPlexClient plex,
        IMediaDeleteService delete,
        IOptions<FeatureOptions> features)
    {
        _plex = plex;
        _delete = delete;
        _features = features.Value;
    }

    [HttpGet("{ratingKey}/children")]
    public async Task<IActionResult> Children(
        string ratingKey, int start = 0, int size = 50, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ratingKey))
        {
            return PlexApiResults.Status(StatusCodes.Status400BadRequest, "not_found");
        }

        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        try
        {
            var page = await _plex.GetChildrenAsync(ratingKey, start, size, ct).ConfigureAwait(false);
            return Ok(new ChildrenResponse
            {
                Total = page.Total,
                Start = start,
                Size = page.Items.Count,
                Items = page.Items.Select(MediaListMapper.Map).ToList()
            });
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }

    [HttpGet("{ratingKey}/thumb")]
    public async Task<IActionResult> Thumb(string ratingKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ratingKey))
        {
            return PlexApiResults.Status(StatusCodes.Status404NotFound, "not_found");
        }

        try
        {
            var thumb = await _plex.GetThumbAsync(ratingKey, ct).ConfigureAwait(false);
            return File(thumb.Bytes, thumb.ContentType);
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }

    [HttpPost("{ratingKey}/delete")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string ratingKey,
        [FromBody] DeleteMediaRequest? request,
        CancellationToken ct)
    {
        var userName = User.Identity?.Name ?? "";
        var fullName = User.FindFirst(ClaimTypes.GivenName)?.Value ?? "";
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        try
        {
            var result = await _delete
                .DeleteAsync(request, ratingKey, userName, fullName, clientIp, ct)
                .ConfigureAwait(false);
            return Ok(new { ok = true, mode = result.Mode, ratingKey = result.RatingKey });
        }
        catch (MediaDeleteException ex)
        {
            return PlexApiResults.Status(ex.StatusCode, ex.Error);
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }

    [HttpGet("{ratingKey}")]
    public async Task<IActionResult> Get(string ratingKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ratingKey))
        {
            return PlexApiResults.Status(StatusCodes.Status404NotFound, "not_found");
        }

        try
        {
            var item = await _plex.GetMetadataAsync(ratingKey, ct).ConfigureAwait(false);
            var allow = false;
            try
            {
                allow = (await _plex.GetServerInfoAsync(ct).ConfigureAwait(false)).AllowMediaDeletion;
            }
            catch (PlexClientException)
            {
                // Metadata can still render if the allow-deletion probe fails.
            }

            return Ok(MediaDetailMapper.Map(item, allow, _features.EnableDelete));
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }
}
