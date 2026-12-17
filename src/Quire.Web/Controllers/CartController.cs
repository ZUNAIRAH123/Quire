using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.Controllers;

[Authorize(Roles = AppRoles.Customer)]
public class CartController(ICartService cart) : StoreController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await cart.GetAsync(UserId, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Add(int productId, int quantity = 1, string? returnUrl = null)
    {
        // A non-number in the quantity box arrives as a model error, not as a quantity.
        var result = ModelState.IsValid
            ? await cart.AddAsync(UserId, productId, quantity)
            : ServiceResult.Fail("Enter a whole number for the quantity.");

        if (!result.Succeeded)
        {
            ShowError(result.Error);
            return RedirectToLocal(returnUrl, "/cart");
        }

        ShowSuccess("Added to your cart.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Update(int productId, int quantity)
    {
        var result = ModelState.IsValid
            ? await cart.UpdateQuantityAsync(UserId, productId, quantity)
            : ServiceResult.Fail("Enter a whole number for the quantity.");

        if (!result.Succeeded)
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int productId)
    {
        await cart.RemoveAsync(UserId, productId);
        ShowSuccess("Removed from your cart.");
        return RedirectToAction(nameof(Index));
    }
}
