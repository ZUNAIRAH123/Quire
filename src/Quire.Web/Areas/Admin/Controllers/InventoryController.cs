using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Areas.Admin.Controllers;

public class InventoryController(IInventoryService inventory, IProductService products) : AdminController
{
    public async Task<IActionResult> Index(
        string? search, bool lowStockOnly = false, int page = 1, CancellationToken cancellationToken = default) =>
        View(await products.SearchAsync(search, null, lowStockOnly, page, cancellationToken));

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var details = await inventory.GetDetailsAsync(id, cancellationToken);
        return details is null ? NotFound() : View(details);
    }

    [HttpPost]
    public async Task<IActionResult> Adjust(
        [Bind(Prefix = "Adjustment")] StockAdjustmentViewModel adjustment, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await inventory.AdjustAsync(adjustment, UserId);
            if (result.Succeeded)
            {
                ShowSuccess("Stock updated.");
                return RedirectToAction(nameof(Details), new { id = adjustment.ProductId });
            }

            ModelState.AddModelError("", result.Error!);
        }

        var details = await inventory.GetDetailsAsync(adjustment.ProductId, cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        details.Adjustment = adjustment;
        return View(nameof(Details), details);
    }
}
