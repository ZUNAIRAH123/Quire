using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Areas.Admin.Controllers;

public class CategoriesController(ICategoryService categories) : AdminController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await categories.GetAllAsync(cancellationToken));

    [HttpGet]
    public IActionResult Create() => View("Edit", new CategoryFormViewModel());

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var form = await categories.GetFormAsync(id, cancellationToken);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Save(CategoryFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await categories.SaveAsync(form);
            if (result.Succeeded)
            {
                ShowSuccess("Category saved.");
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError("", result.Error!);
        }

        return View("Edit", form);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await categories.DeleteAsync(id);
        if (result.Succeeded)
        {
            ShowSuccess("Category deleted.");
        }
        else
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Index));
    }
}
