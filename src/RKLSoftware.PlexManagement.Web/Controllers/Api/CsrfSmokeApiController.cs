using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Web.Filters;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

[Route("api/csrf-smoke")]
[AllowAnonymous]
[DevelopmentOnly]
public sealed class CsrfSmokeApiController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { ok = true });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Post() => Ok(new { ok = true });
}
