using Microsoft.AspNetCore.Mvc;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class ShowsController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Details(string id)
    {
        ViewData["RatingKey"] = id ?? "";
        return View();
    }

    public IActionResult Season(string showKey, string seasonKey)
    {
        ViewData["ShowKey"] = showKey ?? "";
        ViewData["SeasonKey"] = seasonKey ?? "";
        return View();
    }
}
