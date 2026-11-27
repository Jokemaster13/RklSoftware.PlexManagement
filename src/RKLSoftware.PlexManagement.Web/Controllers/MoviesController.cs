using Microsoft.AspNetCore.Mvc;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class MoviesController : Controller
{
    public IActionResult Index() => View();
}
