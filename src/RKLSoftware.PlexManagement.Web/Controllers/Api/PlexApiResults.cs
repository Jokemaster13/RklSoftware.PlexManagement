using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

internal static class PlexApiResults
{
    public static ObjectResult From(PlexClientException ex)
        => ex.Kind switch
        {
            PlexClientErrorKind.Unauthorized => Status(StatusCodes.Status502BadGateway, "token_rejected"),
            PlexClientErrorKind.Unreachable => Status(StatusCodes.Status502BadGateway, "plex_unreachable"),
            PlexClientErrorKind.NotFound => Status(StatusCodes.Status404NotFound, "not_found"),
            PlexClientErrorKind.DeleteFailed => Status(
                StatusCodes.Status502BadGateway, "plex_delete_failed", ex.StatusCode),
            _ => Status(StatusCodes.Status502BadGateway, "unexpected")
        };

    public static ObjectResult Status(int statusCode, string error, int? plexStatusCode = null)
        => plexStatusCode is int code
            ? new ObjectResult(new { error, plexStatusCode = code }) { StatusCode = statusCode }
            : new ObjectResult(new { error }) { StatusCode = statusCode };
}
