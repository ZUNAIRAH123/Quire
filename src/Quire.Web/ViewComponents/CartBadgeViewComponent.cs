using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.ViewComponents;

/// <summary>The number on the cart icon. A view component is a small controller for part of a page.</summary>
public class CartBadgeViewComponent(ICartService cart) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var count = userId is not null && UserClaimsPrincipal.IsInRole(AppRoles.Customer)
            ? await cart.CountItemsAsync(userId, HttpContext.RequestAborted)
            : 0;
        return View(count);
    }
}
