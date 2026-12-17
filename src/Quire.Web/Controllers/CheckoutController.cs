using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Controllers;

[Authorize(Roles = AppRoles.Customer)]
public class CheckoutController(ICartService cart, IAddressService addresses, IOrderService orders) : StoreController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new CheckoutViewModel();
        await FillDisplayDataAsync(model, cancellationToken);

        if (!model.Cart!.CanCheckOut)
        {
            return RedirectToAction("Index", "Cart");
        }

        model.AddressId = model.Addresses.FirstOrDefault(a => a.IsDefault)?.Id;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Index(CheckoutViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await orders.PlaceAsync(UserId, model.AddressId!.Value, model.ExpectedTotal, model.Note);
            if (result.Succeeded)
            {
                ShowSuccess("Thank you! Your order has been placed.");
                return RedirectToAction("Details", "Orders", new { id = result.Value });
            }

            ModelState.AddModelError("", result.Error!);
        }

        await FillDisplayDataAsync(model, HttpContext.RequestAborted);
        if (!model.Cart!.CanCheckOut)
        {
            ShowError(ModelState[""]?.Errors.FirstOrDefault()?.ErrorMessage);
            return RedirectToAction("Index", "Cart");
        }

        return View(model);
    }

    private async Task FillDisplayDataAsync(CheckoutViewModel model, CancellationToken cancellationToken)
    {
        model.Cart = await cart.GetAsync(UserId, cancellationToken);
        model.Addresses = await addresses.GetAllAsync(UserId, cancellationToken);

        // Remove the posted value so that the page shows (and sends back) the newly calculated total.
        ModelState.Remove(nameof(model.ExpectedTotal));
        model.ExpectedTotal = model.Cart.Totals.Total;
    }
}
