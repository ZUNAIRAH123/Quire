using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;

namespace Quire.Web.Areas.Admin.Controllers;

public class CustomersController(ICustomerService customers) : AdminController
{
    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default) =>
        View(await customers.SearchAsync(search, page, cancellationToken));

    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        var customer = await customers.GetDetailsAsync(id, cancellationToken);
        return customer is null ? NotFound() : View(customer);
    }

    [HttpPost]
    public async Task<IActionResult> SetDeactivated(string id, bool deactivated)
    {
        if (!await customers.SetDeactivatedAsync(id, deactivated))
        {
            return NotFound();
        }

        ShowSuccess(deactivated ? "The customer can no longer sign in." : "The customer can sign in again.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
