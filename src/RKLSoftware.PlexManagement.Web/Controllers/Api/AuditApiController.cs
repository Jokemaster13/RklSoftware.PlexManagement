using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Dto;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/audit")]
public sealed class AuditApiController : ControllerBase
{
    private readonly IAuditStore _audit;

    public AuditApiController(IAuditStore audit)
    {
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int start = 0, int size = 50, CancellationToken ct = default)
    {
        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        var (total, items) = await _audit.ListAsync(start, size, ct).ConfigureAwait(false);
        return Ok(new AuditListResponse
        {
            Total = total,
            Start = start,
            Size = items.Count,
            Items = items.Select(Map).ToList()
        });
    }

    private static AuditRowDto Map(DeleteAuditEntry entry) => new()
    {
        Id = entry.Id,
        UtcTimestamp = entry.UtcTimestamp,
        UserName = entry.Username,
        FullName = entry.FullName,
        Action = entry.Action,
        RatingKey = entry.RatingKey,
        Title = entry.Title,
        MediaType = entry.MediaType,
        Success = entry.Success,
        PlexStatusCode = entry.PlexStatusCode,
        ErrorMessage = entry.ErrorMessage,
        Reason = entry.Reason
    };
}
