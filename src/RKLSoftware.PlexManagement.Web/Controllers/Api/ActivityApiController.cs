using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/activity")]
public sealed class ActivityApiController : ControllerBase
{
    private readonly IPlexClient _plex;
    private readonly ILogger<ActivityApiController> _logger;

    public ActivityApiController(IPlexClient plex, ILogger<ActivityApiController> logger)
    {
        _plex = plex;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        try
        {
            var sessions = await _plex.GetSessionsAsync(ct).ConfigureAwait(false);
            IReadOnlyList<PlexActivityItem> activities = [];
            try
            {
                activities = await _plex.GetActivitiesAsync(ct).ConfigureAwait(false);
            }
            catch (PlexClientException ex)
            {
                _logger.LogWarning(ex, "Plex activities failed");
            }

            return Ok(new ActivityResponse
            {
                Sessions = sessions.Select(MapSession).ToList(),
                Activities = activities.Select(MapActivity).ToList()
            });
        }
        catch (PlexClientException ex)
        {
            return PlexApiResults.From(ex);
        }
    }

    private static SessionDto MapSession(PlexSessionItem item)
    {
        var ratingKey = item.RatingKey ?? "";
        var progress = ProgressPercent(item.ViewOffsetMs, item.DurationMs);
        return new SessionDto
        {
            SessionKey = item.SessionKey ?? ratingKey,
            RatingKey = ratingKey,
            Type = item.Type ?? "",
            Title = MediaDisplay.Confirmation(item),
            ShowTitle = string.IsNullOrWhiteSpace(item.GrandparentTitle) ? null : item.GrandparentTitle.Trim(),
            UserTitle = string.IsNullOrWhiteSpace(item.User?.Title) ? null : item.User.Title.Trim(),
            PlayerTitle = string.IsNullOrWhiteSpace(item.Player?.Title) ? null : item.Player.Title.Trim(),
            PlayerProduct = string.IsNullOrWhiteSpace(item.Player?.Product) ? null : item.Player.Product.Trim(),
            State = FormatState(item.Player?.State),
            Location = FormatLocation(item.Session?.Location),
            Stream = FormatStream(item.TranscodeSession?.VideoDecision),
            ProgressPercent = progress,
            Position = MediaDisplay.FormatDuration(item.ViewOffsetMs),
            Duration = MediaDisplay.FormatDuration(item.DurationMs),
            ThumbUrl = ratingKey.Length == 0 ? null : $"/api/metadata/{Uri.EscapeDataString(ratingKey)}/thumb"
        };
    }

    private static ServerActivityDto MapActivity(PlexActivityItem item)
        => new()
        {
            Uuid = item.Uuid ?? "",
            Title = item.Title?.Trim() ?? "",
            Subtitle = string.IsNullOrWhiteSpace(item.Subtitle) ? null : item.Subtitle.Trim(),
            Type = item.Type,
            Progress = item.Progress
        };

    private static int? ProgressPercent(long? viewOffsetMs, long? durationMs)
    {
        if (durationMs is not > 0 || viewOffsetMs is null or < 0)
        {
            return null;
        }

        return (int)Math.Clamp(Math.Round(viewOffsetMs.Value * 100d / durationMs.Value), 0, 100);
    }

    private static string? FormatState(string? state)
    {
        var value = state?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
    }

    private static string? FormatLocation(string? location)
    {
        if (string.Equals(location, "lan", StringComparison.OrdinalIgnoreCase))
        {
            return "LAN";
        }

        if (string.Equals(location, "wan", StringComparison.OrdinalIgnoreCase))
        {
            return "Remote";
        }

        return string.IsNullOrWhiteSpace(location) ? null : location.Trim();
    }

    private static string FormatStream(string? videoDecision)
    {
        if (string.Equals(videoDecision, "transcode", StringComparison.OrdinalIgnoreCase))
        {
            return "Transcode";
        }

        if (string.Equals(videoDecision, "copy", StringComparison.OrdinalIgnoreCase))
        {
            return "Direct stream";
        }

        return "Direct play";
    }
}
