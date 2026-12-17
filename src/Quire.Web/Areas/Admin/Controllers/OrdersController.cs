using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.Areas.Admin.Controllers;

public class OrdersController(IOrderService orders) : AdminController
{
    public async Task<IActionResult> Index(
        string? search, OrderStatus? status, int page = 1, CancellationToken cancellationToken = default) =>
        View(await orders.SearchAsync(search, status, page, cancellationToken));

    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        var order = await orders.GetDetailsAsync(id, cancellationToken: cancellationToken);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost]
    public async Task<IActionResult> ChangeStatus(string id, OrderStatus status, string? note)
    {
        if (!ModelState.IsValid || note?.Length > 200)
        {
            ShowError("Choose a valid status and keep the note under 200 characters.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await orders.ChangeStatusAsync(id, status, UserId, note);
        if (result.Succeeded)
        {
            ShowSuccess($"The order is now {status}.");
        }
        else
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
