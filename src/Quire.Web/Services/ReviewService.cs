using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IReviewService
{
    Task<IReadOnlyList<ReviewViewModel>> GetVisibleAsync(int productId, CancellationToken cancellationToken = default);

    /// <summary>Returns null when the customer has not received the product, so may not review it.</summary>
    Task<ReviewFormViewModel?> GetFormAsync(string userId, int productId, CancellationToken cancellationToken = default);

    Task<ServiceResult> SaveAsync(string userId, ReviewFormViewModel form);
    Task DeleteOwnAsync(string userId, int productId);

    Task<PagedResult<AdminReviewViewModel>> GetForModerationAsync(bool hiddenOnly, int page, CancellationToken cancellationToken = default);
    Task<bool> SetHiddenAsync(int reviewId, bool isHidden);
    Task<bool> DeleteAsync(int reviewId);
}

public class ReviewService(ApplicationDbContext db, TimeProvider clock) : IReviewService
{
    public async Task<IReadOnlyList<ReviewViewModel>> GetVisibleAsync(int productId, CancellationToken cancellationToken = default) =>
        await db.Reviews.AsNoTracking()
            .Where(r => r.ProductId == productId && !r.IsHidden)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(50)
            // Only the first name and initial are public.
            .Select(r => new ReviewViewModel(
                r.Rating, r.Title, r.Comment,
                r.User.Profile!.FirstName + " " + r.User.Profile.LastName.Substring(0, 1) + ".",
                r.CreatedAtUtc))
            .ToListAsync(cancellationToken);

    public async Task<ReviewFormViewModel?> GetFormAsync(string userId, int productId, CancellationToken cancellationToken = default)
    {
        if (!await HasReceivedAsync(userId, productId))
        {
            return null;
        }

        var existing = await db.Reviews.AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.ProductId == productId, cancellationToken);

        return existing is null
            ? new ReviewFormViewModel { ProductId = productId }
            : new ReviewFormViewModel
            {
                ProductId = productId,
                Rating = existing.Rating,
                Title = existing.Title,
                Comment = existing.Comment,
                IsExisting = true
            };
    }

    public async Task<ServiceResult> SaveAsync(string userId, ReviewFormViewModel form)
    {
        if (!await HasReceivedAsync(userId, form.ProductId))
        {
            return ServiceResult.Fail("You can review a product after it has been delivered to you.");
        }

        var review = await db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.ProductId == form.ProductId);
        if (review is null)
        {
            review = new Review { ProductId = form.ProductId, UserId = userId, Title = "", Comment = "" };
            db.Reviews.Add(review);
        }

        review.Rating = form.Rating;
        review.Title = form.Title.Trim();
        review.Comment = form.Comment.Trim();
        review.CreatedAtUtc = clock.GetUtcNow().UtcDateTime;
        // IsHidden is left alone: editing a hidden review must not make it visible again.

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ServiceResult.Fail("Your review was already being saved. Please refresh the page.");
        }

        return ServiceResult.Success();
    }

    public Task DeleteOwnAsync(string userId, int productId) =>
        db.Reviews.Where(r => r.UserId == userId && r.ProductId == productId).ExecuteDeleteAsync();

    public Task<PagedResult<AdminReviewViewModel>> GetForModerationAsync(
        bool hiddenOnly, int page, CancellationToken cancellationToken = default) =>
        db.Reviews.AsNoTracking()
            .Where(r => !hiddenOnly || r.IsHidden)
            .OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id)
            .Select(r => new AdminReviewViewModel(
                r.Id, r.Product.Name, r.Product.Slug, r.User.Email!, r.Rating, r.Title, r.Comment, r.CreatedAtUtc, r.IsHidden))
            .ToPagedResultAsync(page, 15, cancellationToken);

    public async Task<bool> SetHiddenAsync(int reviewId, bool isHidden) =>
        await db.Reviews.Where(r => r.Id == reviewId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsHidden, isHidden)) > 0;

    public async Task<bool> DeleteAsync(int reviewId) =>
        await db.Reviews.Where(r => r.Id == reviewId).ExecuteDeleteAsync() > 0;

    private Task<bool> HasReceivedAsync(string userId, int productId) =>
        db.OrderItems.AnyAsync(i =>
            i.ProductId == productId && i.Order.UserId == userId && i.Order.Status == OrderStatus.Delivered);
}
