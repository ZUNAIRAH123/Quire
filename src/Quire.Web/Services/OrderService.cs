using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IOrderService
{
    /// <summary>Turns the customer's cart into an order and returns the order number.</summary>
    Task<ServiceResult<string>> PlaceAsync(string userId, int addressId, decimal expectedTotal, string? note);

    Task<PagedResult<OrderSummaryViewModel>> GetForCustomerAsync(string userId, int page, CancellationToken cancellationToken = default);
    Task<PagedResult<OrderSummaryViewModel>> SearchAsync(string? search, OrderStatus? status, int page, CancellationToken cancellationToken = default);

    /// <summary>Pass a user id to return the order only when it belongs to that customer.</summary>
    Task<OrderDetailsViewModel?> GetDetailsAsync(string orderNumber, string? ownerId = null, CancellationToken cancellationToken = default);

    Task<ServiceResult> CancelByCustomerAsync(string userId, string orderNumber);
    Task<ServiceResult> ChangeStatusAsync(string orderNumber, OrderStatus newStatus, string adminId, string? note);
}

public class OrderService(
    ApplicationDbContext db,
    IPricingService pricing,
    IOrderNumberGenerator orderNumbers,
    TimeProvider clock,
    ILogger<OrderService> logger) : IOrderService
{
    private const int PageSize = 15;

    public async Task<ServiceResult<string>> PlaceAsync(string userId, int addressId, decimal expectedTotal, string? note)
    {
        // Looking the address up by id AND user stops someone posting another customer's address id.
        var address = await db.Addresses.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
        if (address is null)
        {
            return ServiceResult<string>.Fail("Choose one of your saved delivery addresses.");
        }

        var result = await InTransactionAsync(() => PlaceInTransactionAsync(userId, address, expectedTotal, note),
            r => r.Succeeded);

        if (result.Succeeded)
        {
            logger.LogInformation("Order {OrderNumber} placed", result.Value);
        }

        return result;
    }

    private async Task<ServiceResult<string>> PlaceInTransactionAsync(
        string userId, Address address, decimal expectedTotal, string? note)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        // Step 1: lock this customer's cart. If "Place order" is clicked twice, the second request
        // waits here until the first one commits, and then finds the cart empty.
        await db.Carts.Where(c => c.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAtUtc, now));

        // Step 2: read the lines with today's prices. Ordering by product id makes every checkout
        // lock products in the same sequence, which prevents deadlocks.
        var lines = await db.CartItems.AsNoTracking()
            .Where(i => i.Cart.UserId == userId)
            .OrderBy(i => i.ProductId)
            .Select(i => new
            {
                i.ProductId,
                i.Quantity,
                i.Product.Name,
                i.Product.Sku,
                i.Product.Price,
                IsAvailable = i.Product.IsActive && i.Product.Category.IsActive
            })
            .ToListAsync();

        if (lines.Count == 0)
        {
            return ServiceResult<string>.Fail("Your cart is empty. If you just placed an order, you will find it under My orders.");
        }

        if (lines.FirstOrDefault(l => !l.IsAvailable) is { } unavailable)
        {
            return ServiceResult<string>.Fail($"{unavailable.Name} is no longer sold. Remove it from your cart to continue.");
        }

        // Step 3: the server works out the money. The browser's total is only compared, never used.
        var totals = pricing.Calculate(lines.Sum(l => l.Price * l.Quantity));
        if (totals.Total != expectedTotal)
        {
            return ServiceResult<string>.Fail("Your cart or a price changed while you were checking out. Please review the new total.");
        }

        // Step 4: create the order.
        var order = new Order
        {
            OrderNumber = await NewOrderNumberAsync(),
            UserId = userId,
            PlacedAtUtc = now,
            CustomerNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Subtotal = totals.Subtotal,
            DeliveryFee = totals.DeliveryFee,
            Total = totals.Total,
            DeliveryAddress = new DeliveryAddress
            {
                RecipientName = address.RecipientName,
                PhoneNumber = address.PhoneNumber,
                Line1 = address.Line1,
                Line2 = address.Line2,
                City = address.City,
                Region = address.Region,
                PostalCode = address.PostalCode,
                Country = address.Country
            },
            Payment = new Payment
            {
                Method = PaymentMethod.CashOnDelivery,
                Status = PaymentStatus.Pending,
                Amount = totals.Total
            }
        };
        order.History.Add(new OrderStatusHistory
        {
            Status = OrderStatus.Pending,
            ChangedAtUtc = now,
            ChangedByUserId = userId
        });
        db.Orders.Add(order);

        // Step 5: take the stock. "Is there enough?" and "subtract it" happen in one UPDATE statement,
        // so two customers can never both buy the last unit.
        foreach (var line in lines)
        {
            var updated = await db.Products
                .Where(p => p.Id == line.ProductId && p.StockQuantity >= line.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - line.Quantity));

            if (updated == 0)
            {
                return ServiceResult<string>.Fail($"There is not enough stock of {line.Name}. Update your cart to continue.");
            }

            order.Items.Add(new OrderItem
            {
                ProductId = line.ProductId,
                ProductName = line.Name,
                Sku = line.Sku,
                UnitPrice = line.Price,
                Quantity = line.Quantity
            });
            db.StockMovements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                QuantityChange = -line.Quantity,
                Reason = StockMovementReason.OrderPlaced,
                Order = order,
                CreatedByUserId = userId,
                CreatedAtUtc = now
            });
        }

        // Step 6: save everything and empty the cart.
        await db.SaveChangesAsync();
        await db.CartItems.Where(i => i.Cart.UserId == userId).ExecuteDeleteAsync();
        return ServiceResult<string>.Success(order.OrderNumber);
    }

    public Task<PagedResult<OrderSummaryViewModel>> GetForCustomerAsync(
        string userId, int page, CancellationToken cancellationToken = default) =>
        db.Orders.AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.PlacedAtUtc).ThenByDescending(o => o.Id)
            .Select(ToSummary)
            .ToPagedResultAsync(page, PageSize, cancellationToken);

    public Task<PagedResult<OrderSummaryViewModel>> SearchAsync(
        string? search, OrderStatus? status, int page, CancellationToken cancellationToken = default)
    {
        var query = db.Orders.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(term) || o.User.Email!.Contains(term));
        }

        return query.OrderByDescending(o => o.PlacedAtUtc).ThenByDescending(o => o.Id)
            .Select(ToSummary)
            .ToPagedResultAsync(page, PageSize, cancellationToken);
    }

    public Task<OrderDetailsViewModel?> GetDetailsAsync(
        string orderNumber, string? ownerId = null, CancellationToken cancellationToken = default)
    {
        orderNumber = Normalise(orderNumber);
        return db.Orders.AsNoTracking()
            .Where(o => o.OrderNumber == orderNumber && (ownerId == null || o.UserId == ownerId))
            .Select(o => new OrderDetailsViewModel
            {
                OrderNumber = o.OrderNumber,
                PlacedAtUtc = o.PlacedAtUtc,
                Status = o.Status,
                CustomerNote = o.CustomerNote,
                Subtotal = o.Subtotal,
                DeliveryFee = o.DeliveryFee,
                Total = o.Total,
                DeliveryAddress = o.DeliveryAddress,
                PaymentMethod = o.Payment.Method,
                PaymentStatus = o.Payment.Status,
                PaidAtUtc = o.Payment.PaidAtUtc,
                CustomerId = o.UserId,
                CustomerName = o.User.Profile!.FirstName + " " + o.User.Profile.LastName,
                CustomerEmail = o.User.Email!,
                Lines = o.Items.OrderBy(i => i.Id).Select(i => new OrderLineViewModel(
                    i.ProductName,
                    i.Sku,
                    i.Product.Slug,
                    i.Product.Images.OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => m.Url).FirstOrDefault(),
                    i.UnitPrice,
                    i.Quantity)).ToList(),
                History = o.History.OrderBy(h => h.ChangedAtUtc).ThenBy(h => h.Id).Select(h => new OrderEventViewModel(
                    h.Status,
                    h.ChangedAtUtc,
                    h.Note,
                    h.ChangedByUser!.Email)).ToList()
            })
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ServiceResult> CancelByCustomerAsync(string userId, string orderNumber)
    {
        orderNumber = Normalise(orderNumber);
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.OrderNumber == orderNumber && o.UserId == userId)
            .Select(o => new { o.Status })
            .FirstOrDefaultAsync();

        if (order is null)
        {
            return ServiceResult.Fail("Order not found.");
        }

        return OrderWorkflow.CustomerCanCancel(order.Status)
            ? await MoveAsync(orderNumber, order.Status, OrderStatus.Cancelled, userId, "Cancelled by the customer")
            : ServiceResult.Fail("This order is already being prepared, so it can no longer be cancelled online.");
    }

    public async Task<ServiceResult> ChangeStatusAsync(string orderNumber, OrderStatus newStatus, string adminId, string? note)
    {
        orderNumber = Normalise(orderNumber);
        var current = await db.Orders.AsNoTracking()
            .Where(o => o.OrderNumber == orderNumber)
            .Select(o => (OrderStatus?)o.Status)
            .FirstOrDefaultAsync();

        if (current is null)
        {
            return ServiceResult.Fail("Order not found.");
        }

        return OrderWorkflow.CanMove(current.Value, newStatus)
            ? await MoveAsync(orderNumber, current.Value, newStatus, adminId, note)
            : ServiceResult.Fail($"An order that is {current} cannot be changed to {newStatus}.");
    }

    private Task<ServiceResult> MoveAsync(
        string orderNumber, OrderStatus from, OrderStatus to, string changedBy, string? note) =>
        InTransactionAsync(async () =>
        {
            // "Only if the status is still what we read" protects against two people acting at once,
            // for example a customer cancelling while an admin ships. The loser updates zero rows.
            var updated = await db.Orders
                .Where(o => o.OrderNumber == orderNumber && o.Status == from)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, to));
            if (updated == 0)
            {
                return ServiceResult.Fail("Someone else has just updated this order. Please check its new status.");
            }

            var now = clock.GetUtcNow().UtcDateTime;
            var order = await db.Orders.Include(o => o.Items).Include(o => o.Payment)
                .SingleAsync(o => o.OrderNumber == orderNumber);

            db.OrderStatusHistory.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                Status = to,
                ChangedAtUtc = now,
                ChangedByUserId = changedBy,
                Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
            });

            if (to == OrderStatus.Delivered)
            {
                // Cash on Delivery: the money arrives together with the parcel.
                order.Payment.Status = PaymentStatus.Paid;
                order.Payment.PaidAtUtc = now;
            }
            else if (to == OrderStatus.Cancelled)
            {
                order.Payment.Status = PaymentStatus.Cancelled;
                await ReturnStockAsync(order, changedBy, now);
            }

            await db.SaveChangesAsync();
            return ServiceResult.Success();
        }, r => r.Succeeded);

    private async Task ReturnStockAsync(Order order, string changedBy, DateTime now)
    {
        foreach (var item in order.Items.OrderBy(i => i.ProductId))
        {
            await db.Products.Where(p => p.Id == item.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + item.Quantity));

            db.StockMovements.Add(new StockMovement
            {
                ProductId = item.ProductId,
                QuantityChange = item.Quantity,
                Reason = StockMovementReason.OrderCancelled,
                OrderId = order.Id,
                CreatedByUserId = changedBy,
                CreatedAtUtc = now
            });
        }
    }

    /// <summary>
    /// Runs the work in one database transaction: everything is saved, or nothing is.
    /// The execution strategy repeats the whole unit if Azure SQL drops the connection.
    /// </summary>
    private Task<T> InTransactionAsync<T>(Func<Task<T>> work, Func<T, bool> shouldCommit) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await work();

            if (shouldCommit(result))
            {
                await transaction.CommitAsync();
            }
            else
            {
                await transaction.RollbackAsync();
                db.ChangeTracker.Clear();
            }

            return result;
        });

    // Links on this site are lower case, while order numbers are stored in upper case.
    private static string Normalise(string orderNumber) => orderNumber.Trim().ToUpperInvariant();

    private async Task<string> NewOrderNumberAsync()
    {
        // About a billion combinations per day, so a clash is very unlikely, but checking is cheap
        // and the unique index is there as the final guarantee.
        string number;
        do
        {
            number = orderNumbers.Next();
        }
        while (await db.Orders.AnyAsync(o => o.OrderNumber == number));

        return number;
    }

    internal static readonly Expression<Func<Order, OrderSummaryViewModel>> ToSummary = o => new OrderSummaryViewModel(
        o.OrderNumber,
        o.PlacedAtUtc,
        o.Status,
        o.Payment.Status,
        o.Items.Sum(i => i.Quantity),
        o.Total,
        o.User.Profile!.FirstName + " " + o.User.Profile.LastName,
        o.User.Email!);
}
