using Microsoft.AspNetCore.Mvc;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class MediaController : Controller
{
    public IActionResult Details(string id)
    {
        ViewData["RatingKey"] = id ?? "";
        return View();
    }
}
