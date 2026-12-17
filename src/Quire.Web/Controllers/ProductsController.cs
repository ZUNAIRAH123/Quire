using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Models;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Controllers;

public class ProductsController(ICatalogService catalog, IReviewService reviews) : StoreController
{
    public async Task<IActionResult> Index([FromQuery] CatalogFilter filter, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            // Keep the invalid text on screen with its message, but do not search with it.
            return View(await catalog.SearchAsync(new CatalogFilter(), cancellationToken));
        }

        return View(await catalog.SearchAsync(filter, cancellationToken));
    }

    [HttpGet("products/{slug}")]
    public async Task<IActionResult> Details(string slug, CancellationToken cancellationToken)
    {
        var customerId = User.IsInRole(AppRoles.Customer) ? UserId : null;
        var product = await catalog.GetProductAsync(slug, customerId, cancellationToken);
        return product is null ? NotFound() : View(product);
    }

    [HttpPost("products/{slug}/review")]
    [Authorize(Roles = AppRoles.Customer)]
    public async Task<IActionResult> Review(
        string slug, [Bind(Prefix = "ReviewForm")] ReviewFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var product = await catalog.GetProductAsync(slug, UserId, cancellationToken);
            if (product is null)
            {
                return NotFound();
            }

            if (product.ReviewForm is not null)
            {
                form.IsExisting = product.ReviewForm.IsExisting;
                product.ReviewForm = form;
            }

            return View(nameof(Details), product);
        }

        var result = await reviews.SaveAsync(UserId, form);
        if (result.Succeeded)
        {
            ShowSuccess("Thank you. Your review is saved.");
        }
        else
        {
            ShowError(result.Error);
        }

        return RedirectToAction(nameof(Details), new { slug });
    }

    [HttpPost("products/{slug}/review/delete")]
    [Authorize(Roles = AppRoles.Customer)]
    public async Task<IActionResult> DeleteReview(string slug, int productId)
    {
        await reviews.DeleteOwnAsync(UserId, productId);
        ShowSuccess("Your review was deleted.");
        return RedirectToAction(nameof(Details), new { slug });
    }
}
