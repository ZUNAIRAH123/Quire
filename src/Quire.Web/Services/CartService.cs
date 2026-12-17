using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface ICartService
{
    Task<CartViewModel> GetAsync(string userId, CancellationToken cancellationToken = default);
    Task<int> CountItemsAsync(string userId, CancellationToken cancellationToken = default);
    Task<ServiceResult> AddAsync(string userId, int productId, int quantity);
    Task<ServiceResult> UpdateQuantityAsync(string userId, int productId, int quantity);
    Task RemoveAsync(string userId, int productId);
}

public class CartService(
    ApplicationDbContext db,
    IPricingService pricing,
    IOptions<ShopOptions> options,
    TimeProvider clock) : ICartService
{
    private readonly ShopOptions _store = options.Value;

    public async Task<CartViewModel> GetAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Prices come from the Products table every time, so the cart always shows today's price.
        var lines = await db.CartItems.AsNoTracking()
            .Where(i => i.Cart.UserId == userId)
            .OrderBy(i => i.Id)
            .Select(i => new CartLineViewModel
            {
                ProductId = i.ProductId,
                Name = i.Product.Name,
                Slug = i.Product.Slug,
                ImageUrl = i.Product.Images.OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => m.Url).FirstOrDefault(),
                UnitPrice = i.Product.Price,
                Quantity = i.Quantity,
                StockQuantity = i.Product.StockQuantity,
                IsAvailable = i.Product.IsActive && i.Product.Category.IsActive
            })
            .ToListAsync(cancellationToken);

        var totals = pricing.Calculate(lines.Sum(l => l.LineTotal));
        return new CartViewModel(lines, totals, _store.FreeDeliveryThreshold, _store.MaxQuantityPerItem);
    }

    public Task<int> CountItemsAsync(string userId, CancellationToken cancellationToken = default) =>
        db.CartItems.Where(i => i.Cart.UserId == userId).SumAsync(i => i.Quantity, cancellationToken);

    public async Task<ServiceResult> AddAsync(string userId, int productId, int quantity)
    {
        var cart = await db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.UserId == userId);
        if (cart is null)
        {
            cart = new Cart { UserId = userId };
            db.Carts.Add(cart);
        }

        var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        var newQuantity = (item?.Quantity ?? 0) + quantity;

        var check = await ValidateQuantityAsync(productId, quantity < 1 ? quantity : newQuantity);
        if (!check.Succeeded)
        {
            return check;
        }

        if (item is null)
        {
            cart.Items.Add(new CartItem { ProductId = productId, Quantity = newQuantity });
        }
        else
        {
            item.Quantity = newQuantity;
        }

        cart.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two clicks arrived together and the unique index rejected the second row.
            return ServiceResult.Fail("Your cart changed at the same moment. Please try again.");
        }

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> UpdateQuantityAsync(string userId, int productId, int quantity)
    {
        // Filtering by userId means one customer can never touch another customer's cart.
        var item = await db.CartItems.FirstOrDefaultAsync(i => i.Cart.UserId == userId && i.ProductId == productId);
        if (item is null)
        {
            return ServiceResult.Fail("That item is no longer in your cart.");
        }

        var check = await ValidateQuantityAsync(productId, quantity);
        if (!check.Succeeded)
        {
            return check;
        }

        item.Quantity = quantity;
        await db.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public Task RemoveAsync(string userId, int productId) =>
        db.CartItems.Where(i => i.Cart.UserId == userId && i.ProductId == productId).ExecuteDeleteAsync();

    private async Task<ServiceResult> ValidateQuantityAsync(int productId, int quantity)
    {
        if (quantity < 1)
        {
            return ServiceResult.Fail("The quantity must be at least 1.");
        }

        if (quantity > _store.MaxQuantityPerItem)
        {
            return ServiceResult.Fail($"You can order up to {_store.MaxQuantityPerItem} of each item.");
        }

        var stock = await db.Products
            .Where(p => p.Id == productId && p.IsActive && p.Category.IsActive)
            .Select(p => (int?)p.StockQuantity)
            .FirstOrDefaultAsync();

        return stock switch
        {
            null => ServiceResult.Fail("That product is not available."),
            0 => ServiceResult.Fail("That product is out of stock."),
            _ when stock < quantity => ServiceResult.Fail($"Only {stock} in stock."),
            _ => ServiceResult.Success()
        };
    }
}
