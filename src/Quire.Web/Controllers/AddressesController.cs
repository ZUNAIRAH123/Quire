using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Controllers;

[Authorize(Roles = AppRoles.Customer)]
public class AddressesController(IAddressService addresses) : StoreController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await addresses.GetAllAsync(UserId, cancellationToken));

    [HttpGet]
    public IActionResult Create(string? returnUrl = null) =>
        View("Edit", new AddressFormViewModel { ReturnUrl = returnUrl });

    [HttpGet]
    public async Task<IActionResult> Edit(int id, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        var form = await addresses.GetFormAsync(UserId, id, cancellationToken);
        if (form is null)
        {
            return NotFound();
        }

        form.ReturnUrl = returnUrl;
        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Save(AddressFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await addresses.SaveAsync(UserId, form);
            if (result.Succeeded)
            {
                ShowSuccess("Address saved.");
                return RedirectToLocal(form.ReturnUrl, "/addresses");
            }

            ModelState.AddModelError("", result.Error!);
        }

        return View("Edit", form);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await addresses.DeleteAsync(UserId, id);
        ShowSuccess("Address deleted.");
        return RedirectToAction(nameof(Index));
    }
}
