using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Areas.Admin.Controllers;

public class ProductsController(IProductService products, ICategoryService categories) : AdminController
{
    public async Task<IActionResult> Index(
        string? search, int? categoryId, bool lowStockOnly = false, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewData["Categories"] = await categories.GetAllAsync(cancellationToken);
        return View(await products.SearchAsync(search, categoryId, lowStockOnly, page, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var form = new ProductFormViewModel();
        await products.FillDisplayDataAsync(form, cancellationToken);
        return View("Edit", form);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var form = await products.GetFormAsync(id, cancellationToken);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> Save(ProductFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await products.SaveAsync(form, UserId);
            if (result.Succeeded)
            {
                ShowSuccess("Product saved.");
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError("", result.Error!);
        }

        await products.FillDisplayDataAsync(form, HttpContext.RequestAborted);
        return View("Edit", form);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await products.DeleteAsync(id);
        if (result.Succeeded)
        {
            ShowSuccess(result.Value!);
        }
        else
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Index));
    }
}
