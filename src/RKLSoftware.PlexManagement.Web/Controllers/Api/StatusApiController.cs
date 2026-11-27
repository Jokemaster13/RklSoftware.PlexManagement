using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/status")]
public sealed class StatusApiController : ControllerBase
{
    private readonly IPlexClient _plex;
    private readonly IOptions<PlexOptions> _options;
    private readonly FeatureOptions _features;
    private readonly ILogger<StatusApiController> _logger;

    public StatusApiController(
        IPlexClient plex,
        IOptions<PlexOptions> options,
        IOptions<FeatureOptions> features,
        ILogger<StatusApiController> logger)
    {
        _plex = plex;
        _options = options;
        _features = features.Value;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var opt = _options.Value;
        var dto = new PlexStatusDto { EnableDelete = _features.EnableDelete };
        if (string.IsNullOrWhiteSpace(opt.BaseUrl) || string.IsNullOrWhiteSpace(opt.Token))
        {
            dto.Configured = false;
            dto.Error = "not_configured";
            return Ok(dto);
        }

        dto.Configured = true;
        dto.BaseUrlHost = FormatHost(opt.BaseUrl);

        try
        {
            var identity = await _plex.GetIdentityAsync(ct).ConfigureAwait(false);
            dto.Reachable = true;
            dto.MachineIdentifier = identity.MachineIdentifier;
            dto.Version = identity.Version;
        }
        catch (PlexClientException)
        {
            dto.Reachable = false;
            dto.Error = "unreachable";
            return Ok(dto);
        }

        try
        {
            var info = await _plex.GetServerInfoAsync(ct).ConfigureAwait(false);
            dto.TokenValid = true;
            dto.AllowMediaDeletion = info.AllowMediaDeletion;
            dto.MachineIdentifier = info.MachineIdentifier ?? dto.MachineIdentifier;
            dto.Version = info.Version ?? dto.Version;
        }
        catch (PlexClientException ex) when (ex.Kind == PlexClientErrorKind.Unauthorized)
        {
            dto.TokenValid = false;
            dto.Error = "token_rejected";
            return Ok(dto);
        }
        catch (PlexClientException ex) when (ex.Kind == PlexClientErrorKind.Unreachable)
        {
            dto.TokenValid = false;
            dto.Error = "unreachable";
            return Ok(dto);
        }
        catch (PlexClientException ex)
        {
            _logger.LogWarning("Plex GET / returned {PlexStatusCode}", ex.StatusCode);
            dto.TokenValid = false;
            dto.Error = "unexpected";
            return Ok(dto);
        }

        try
        {
            var sections = await _plex.GetSectionsAsync(ct).ConfigureAwait(false);
            dto.Libraries = sections
                .Where(s => s.Type is "movie" or "show")
                .Select(s => new LibraryDto
                {
                    Key = s.Key ?? "",
                    Title = s.Title ?? "",
                    Type = s.Type ?? ""
                })
                .ToList();
        }
        catch (PlexClientException ex) when (ex.Kind == PlexClientErrorKind.Unauthorized)
        {
            dto.TokenValid = false;
            dto.Error = "token_rejected";
            dto.Libraries = [];
        }

        return Ok(dto);
    }

    private static string? FormatHost(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        return uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
    }
}
