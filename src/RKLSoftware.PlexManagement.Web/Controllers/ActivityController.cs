using Microsoft.AspNetCore.Mvc;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class ActivityController : Controller
{
    public IActionResult Index() => View();
}
