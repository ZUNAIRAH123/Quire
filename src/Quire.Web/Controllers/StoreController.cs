using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace Quire.Web.Controllers;

/// <summary>Small helpers shared by all controllers.</summary>
public abstract class StoreController : Controller
{
    /// <summary>The signed-in user's id, taken from the encrypted login cookie and never from the form.</summary>
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("This action needs a signed-in user.");

    // TempData survives exactly one redirect, which suits the "post, redirect, show a message" pattern.
    protected void ShowSuccess(string message) => TempData["Success"] = message;

    protected void ShowError(string? message) => TempData["Error"] = message;

    /// <summary>
    /// Follows a return address only when it is inside this site. Otherwise a crafted login link
    /// could forward customers to a fake copy of the shop (open redirect).
    /// </summary>
    protected IActionResult RedirectToLocal(string? returnUrl, string fallback = "/") =>
        LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : fallback);
}
