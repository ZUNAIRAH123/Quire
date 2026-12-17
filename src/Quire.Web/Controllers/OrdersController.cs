using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.Controllers;

[Authorize(Roles = AppRoles.Customer)]
public class OrdersController(IOrderService orders) : StoreController
{
    public async Task<IActionResult> Index(int page = 1, CancellationToken cancellationToken = default) =>
        View(await orders.GetForCustomerAsync(UserId, page, cancellationToken));

    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        // Another customer's order number gives "not found", which does not even confirm it exists.
        var order = await orders.GetDetailsAsync(id, UserId, cancellationToken);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(string id)
    {
        var result = await orders.CancelByCustomerAsync(UserId, id);
        if (result.Succeeded)
        {
            ShowSuccess("Your order was cancelled. Nothing will be collected.");
        }
        else
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
