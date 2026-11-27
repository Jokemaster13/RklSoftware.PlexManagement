using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/shows")]
public sealed class ShowsApiController : ControllerBase
{
    private readonly IPlexClient _plex;

    public ShowsApiController(IPlexClient plex)
    {
        _plex = plex;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        string? sectionKey, int start = 0, int size = 50, string? q = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sectionKey))
        {
            return PlexApiResults.Status(StatusCodes.Status400BadRequest, "section_key_required");
        }

        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        try
        {
            var sections = await _plex.GetSectionsAsync(ct).ConfigureAwait(false);
            var section = sections.FirstOrDefault(s =>
                string.Equals(s.Key, sectionKey, StringComparison.Ordinal)
                && string.Equals(s.Type, "show", StringComparison.OrdinalIgnoreCase));
            if (section is null)
            {
                return PlexApiResults.Status(StatusCodes.Status404NotFound, "section_not_found");
            }

            var page = await _plex.GetSectionItemsAsync(sectionKey, PlexLibraryType.Show, start, size, q, ct)
                .ConfigureAwait(false);
            return Ok(new MovieListResponse
            {
                Total = page.Total,
                Start = start,
                Size = page.Items.Count,
                SectionKey = sectionKey,
                SectionTitle = section.Title ?? "",
                Items = page.Items.Select(MediaListMapper.Map).ToList()
            });
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }
}
