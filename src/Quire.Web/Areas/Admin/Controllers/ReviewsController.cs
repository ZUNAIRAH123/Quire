using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;

namespace Quire.Web.Areas.Admin.Controllers;

public class ReviewsController(IReviewService reviews) : AdminController
{
    public async Task<IActionResult> Index(bool hiddenOnly = false, int page = 1, CancellationToken cancellationToken = default) =>
        View(await reviews.GetForModerationAsync(hiddenOnly, page, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> SetHidden(int id, bool hidden)
    {
        if (!await reviews.SetHiddenAsync(id, hidden))
        {
            return NotFound();
        }

        ShowSuccess(hidden ? "The review is hidden from the shop." : "The review is visible again.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await reviews.DeleteAsync(id))
        {
            return NotFound();
        }

        ShowSuccess("The review was deleted.");
        return RedirectToAction(nameof(Index));
    }
}
