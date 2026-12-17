using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;

namespace Quire.Web.Controllers;

public class HomeController(ICatalogService catalog) : StoreController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await catalog.GetHomeAsync(cancellationToken));

    public IActionResult Privacy() => View();

    // These two can be reached after a failed POST, so they skip the anti-forgery check.
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        // The reference lets support find the matching log entry without exposing any details.
        ViewData["Reference"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }

    [IgnoreAntiforgeryToken]
    [Route("Home/Status/{code:int}")]
    public IActionResult Status(int code) => View(code);
}
