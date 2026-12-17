using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IInventoryService
{
    Task<InventoryDetailsViewModel?> GetDetailsAsync(int productId, CancellationToken cancellationToken = default);
    Task<ServiceResult> AdjustAsync(StockAdjustmentViewModel adjustment, string adminId);
}

public class InventoryService(ApplicationDbContext db, TimeProvider clock) : IInventoryService
{
    /// <summary>Reasons an admin may choose. The order reasons are written by the order service only.</summary>
    public static readonly StockMovementReason[] ManualReasons =
        [StockMovementReason.Restock, StockMovementReason.Correction, StockMovementReason.Damaged];

    public async Task<InventoryDetailsViewModel?> GetDetailsAsync(int productId, CancellationToken cancellationToken = default)
    {
        var product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.ProductId == productId)
            .OrderByDescending(m => m.CreatedAtUtc).ThenByDescending(m => m.Id)
            .Take(50)
            .Select(m => new StockMovementViewModel(
                m.CreatedAtUtc, m.QuantityChange, m.Reason, m.Note, m.Order!.OrderNumber, m.CreatedByUser!.Email))
            .ToListAsync(cancellationToken);

        return new InventoryDetailsViewModel(
            product.Id, product.Name, product.Sku, product.StockQuantity, product.LowStockThreshold, movements);
    }

    public async Task<ServiceResult> AdjustAsync(StockAdjustmentViewModel adjustment, string adminId)
    {
        var change = adjustment.QuantityChange ?? 0;
        if (change == 0)
        {
            return ServiceResult.Fail("Enter how many units to add, or a negative number to remove.");
        }

        if (!ManualReasons.Contains(adjustment.Reason))
        {
            return ServiceResult.Fail("Choose a valid reason.");
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();

            // A relative change (+10) is safe even if an order arrives at the same moment.
            // Typing a new absolute number would overwrite that sale.
            var updated = await db.Products
                .Where(p => p.Id == adjustment.ProductId && p.StockQuantity + change >= 0)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + change));

            if (updated == 0)
            {
                return ServiceResult.Fail("That would make the stock negative. Check the current quantity and try again.");
            }

            db.StockMovements.Add(new StockMovement
            {
                ProductId = adjustment.ProductId,
                QuantityChange = change,
                Reason = adjustment.Reason,
                Note = string.IsNullOrWhiteSpace(adjustment.Note) ? null : adjustment.Note.Trim(),
                CreatedByUserId = adminId,
                CreatedAtUtc = clock.GetUtcNow().UtcDateTime
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return ServiceResult.Success();
        });
    }
}
