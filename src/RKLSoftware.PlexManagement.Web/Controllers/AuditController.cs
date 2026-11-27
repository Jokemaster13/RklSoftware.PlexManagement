using Microsoft.AspNetCore.Mvc;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class AuditController : Controller
{
    public IActionResult Index() => View();
}
