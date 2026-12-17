using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface ICatalogService
{
    Task<HomeViewModel> GetHomeAsync(CancellationToken cancellationToken = default);
    Task<CatalogViewModel> SearchAsync(CatalogFilter filter, CancellationToken cancellationToken = default);
    Task<ProductDetailsViewModel?> GetProductAsync(string slug, string? userId, CancellationToken cancellationToken = default);
}

/// <summary>Everything a shopper can read. Only active products in active categories are visible.</summary>
public class CatalogService(ApplicationDbContext db, IReviewService reviews, IOptions<ShopOptions> store) : ICatalogService
{
    private const int PageSize = 12;

    public async Task<HomeViewModel> GetHomeAsync(CancellationToken cancellationToken = default)
    {
        var featured = await VisibleProducts()
            .Where(p => p.IsFeatured)
            .OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Take(8)
            .Select(ToCard)
            .ToListAsync(cancellationToken);

        return new HomeViewModel(featured, await GetCategoriesAsync(cancellationToken));
    }

    public async Task<CatalogViewModel> SearchAsync(CatalogFilter filter, CancellationToken cancellationToken = default)
    {
        // Each step adds to the query. Nothing is sent to SQL Server until the page is requested.
        var query = VisibleProducts();

        var search = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(p => p.Name.Contains(search));
        }

        if (!string.IsNullOrEmpty(filter.Category))
        {
            query = query.Where(p => p.Category.Slug == filter.Category);
        }

        if (filter.MinPrice is { } min)
        {
            query = query.Where(p => p.Price >= min);
        }

        if (filter.MaxPrice is { } max)
        {
            query = query.Where(p => p.Price <= max);
        }

        if (filter.InStockOnly)
        {
            query = query.Where(p => p.StockQuantity > 0);
        }

        // The Id tie-breaker keeps the order stable, so no product repeats or vanishes between pages.
        var sorted = filter.Sort switch
        {
            ProductSort.PriceLowToHigh => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ProductSort.PriceHighToLow => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            ProductSort.Name => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id)
        };

        var products = await sorted.Select(ToCard).ToPagedResultAsync(filter.Page, PageSize, cancellationToken);
        return new CatalogViewModel(filter, products, await GetCategoriesAsync(cancellationToken));
    }

    public async Task<ProductDetailsViewModel?> GetProductAsync(
        string slug, string? userId, CancellationToken cancellationToken = default)
    {
        var product = await VisibleProducts()
            .Where(p => p.Slug == slug)
            .Select(p => new ProductDetailsViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Slug = p.Slug,
                Sku = p.Sku,
                Description = p.Description,
                CategoryName = p.Category.Name,
                CategorySlug = p.Category.Slug,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                LowStockThreshold = p.LowStockThreshold,
                ImageUrls = p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => i.Url).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
        {
            return null;
        }

        product.Reviews = await reviews.GetVisibleAsync(product.Id, cancellationToken);
        product.ReviewForm = userId is null
            ? null
            : await reviews.GetFormAsync(userId, product.Id, cancellationToken);
        product.MaxQuantity = Math.Min(product.StockQuantity, store.Value.MaxQuantityPerItem);
        return product;
    }

    private IQueryable<Product> VisibleProducts() =>
        db.Products.AsNoTracking().Where(p => p.IsActive && p.Category.IsActive);

    private Task<List<CategoryLinkViewModel>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        db.Categories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryLinkViewModel(c.Name, c.Slug, c.Description, c.Products.Count(p => p.IsActive)))
            .ToListAsync(cancellationToken);

    // Projecting to a small view model means SQL returns only the columns a card needs.
    private static readonly Expression<Func<Product, ProductCardViewModel>> ToCard = p => new ProductCardViewModel
    {
        Id = p.Id,
        Name = p.Name,
        Slug = p.Slug,
        CategoryName = p.Category.Name,
        Price = p.Price,
        StockQuantity = p.StockQuantity,
        LowStockThreshold = p.LowStockThreshold,
        ImageUrl = p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => i.Url).FirstOrDefault(),
        AverageRating = p.Reviews.Where(r => !r.IsHidden).Average(r => (double?)r.Rating),
        ReviewCount = p.Reviews.Count(r => !r.IsHidden)
    };
}
