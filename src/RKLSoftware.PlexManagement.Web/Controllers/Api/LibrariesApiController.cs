using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/libraries")]
public sealed class LibrariesApiController : ControllerBase
{
    private readonly IPlexClient _plex;
    private readonly IMediaDeleteService _delete;

    public LibrariesApiController(IPlexClient plex, IMediaDeleteService delete)
    {
        _plex = plex;
        _delete = delete;
    }

    [HttpPost("{sectionKey}/empty-trash")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EmptyTrash(
        string sectionKey,
        [FromBody] EmptyTrashRequest? request,
        CancellationToken ct)
    {
        var userName = User.Identity?.Name ?? "";
        var fullName = User.FindFirst(ClaimTypes.GivenName)?.Value ?? "";
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        try
        {
            var result = await _delete
                .EmptyTrashAsync(request, sectionKey, userName, fullName, clientIp, ct)
                .ConfigureAwait(false);
            return Ok(new { ok = true, sectionKey = result.SectionKey, refreshed = result.Refreshed });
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

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        try
        {
            var sections = await _plex.GetSectionsAsync(ct).ConfigureAwait(false);
            var items = sections
                .Where(s => s.Type is "movie" or "show")
                .Select(s => new LibraryDto
                {
                    Key = s.Key ?? "",
                    Title = s.Title ?? "",
                    Type = s.Type ?? ""
                })
                .ToList();
            return Ok(new LibrariesResponse { Items = items });
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }
}
