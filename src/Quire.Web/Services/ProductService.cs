using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IProductService
{
    Task<PagedResult<ProductListItemViewModel>> SearchAsync(string? search, int? categoryId, bool lowStockOnly, int page, CancellationToken cancellationToken = default);
    Task<ProductFormViewModel?> GetFormAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Fills the parts of the form that are shown but not posted back.</summary>
    Task FillDisplayDataAsync(ProductFormViewModel form, CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> SaveAsync(ProductFormViewModel form, string adminId);

    /// <summary>Deletes a product that was never sold; archives one that was.</summary>
    Task<ServiceResult<string>> DeleteAsync(int id);
}

public class ProductService(
    ApplicationDbContext db,
    IProductImageStorage images,
    IOptions<UploadOptions> uploadOptions,
    TimeProvider clock) : IProductService
{
    public Task<PagedResult<ProductListItemViewModel>> SearchAsync(
        string? search, int? categoryId, bool lowStockOnly, int page, CancellationToken cancellationToken = default)
    {
        var query = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }

        if (categoryId is not null)
        {
            query = query.Where(p => p.CategoryId == categoryId);
        }

        if (lowStockOnly)
        {
            query = query.Where(p => p.StockQuantity <= p.LowStockThreshold);
        }

        return query.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProductListItemViewModel(
                p.Id, p.Name, p.Sku, p.Category.Name, p.Price, p.StockQuantity, p.LowStockThreshold, p.IsActive, p.IsFeatured,
                p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => i.Url).FirstOrDefault()))
            .ToPagedResultAsync(page, 15, cancellationToken);
    }

    public async Task<ProductFormViewModel?> GetFormAsync(int id, CancellationToken cancellationToken = default)
    {
        var form = await db.Products.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductFormViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                CategoryId = p.CategoryId,
                Description = p.Description,
                Price = p.Price,
                LowStockThreshold = p.LowStockThreshold,
                IsActive = p.IsActive,
                IsFeatured = p.IsFeatured,
                EditToken = p.EditToken
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (form is not null)
        {
            await FillDisplayDataAsync(form, cancellationToken);
            form.MainImageId = form.ExistingImages.FirstOrDefault()?.Id;
        }

        return form;
    }

    public async Task FillDisplayDataAsync(ProductFormViewModel form, CancellationToken cancellationToken = default)
    {
        form.Categories = await db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);
        form.ExistingImages = await db.ProductImages.AsNoTracking()
            .Where(i => i.ProductId == form.Id)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<int>> SaveAsync(ProductFormViewModel form, string adminId)
    {
        var error = await ValidateAsync(form);
        if (error is not null)
        {
            return ServiceResult<int>.Fail(error);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var name = form.Name.Trim();

        Product product;
        if (form.Id == 0)
        {
            product = NewProduct(form, name, adminId, now);
            db.Products.Add(product);
        }
        else
        {
            var existing = await db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == form.Id);
            if (existing is null)
            {
                return ServiceResult<int>.Fail("Product not found.");
            }

            product = existing;

            // Tell EF which version the admin was looking at. If someone saved in between,
            // the UPDATE matches no rows and EF throws DbUpdateConcurrencyException.
            db.Entry(product).Property(p => p.EditToken).OriginalValue = form.EditToken;
        }

        if (product.Name != name || form.Id == 0)
        {
            product.Slug = await UniqueSlugAsync(name, form.Id);
        }

        product.Name = name;
        product.Sku = form.Sku.Trim().ToUpperInvariant();
        product.CategoryId = form.CategoryId!.Value;
        product.Description = form.Description.Trim();
        product.Price = form.Price!.Value;
        product.LowStockThreshold = form.LowStockThreshold;
        product.IsActive = form.IsActive;
        product.IsFeatured = form.IsFeatured;
        product.UpdatedAtUtc = now;
        product.EditToken = Guid.NewGuid();

        var removedUrls = RemoveImages(product, form.RemoveImageIds);
        var addedUrls = await AddImagesAsync(product, form);
        OrderImages(product, form.MainImageId);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
        {
            // Nothing was saved, so the files written a moment ago are no longer needed.
            addedUrls.ForEach(images.Delete);
            return ServiceResult<int>.Fail(exception is DbUpdateConcurrencyException
                ? "Another admin changed this product while you were editing. Reload the page to see the latest version."
                : "The product could not be saved. Check that the SKU is not used by another product.");
        }

        // Old files go only after the database no longer points at them.
        removedUrls.ForEach(images.Delete);
        return ServiceResult<int>.Success(product.Id);
    }

    public async Task<ServiceResult<string>> DeleteAsync(int id)
    {
        var product = await db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
        if (product is null)
        {
            return ServiceResult<string>.Fail("Product not found.");
        }

        if (await db.OrderItems.AnyAsync(i => i.ProductId == id))
        {
            product.IsActive = false;
            product.IsFeatured = false;
            product.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            product.EditToken = Guid.NewGuid();
            await db.SaveChangesAsync();
            return ServiceResult<string>.Success(
                $"{product.Name} has been sold before, so it was hidden from the shop instead of deleted. Past orders keep their details.");
        }

        var urls = product.Images.Select(i => i.Url).ToList();
        db.Products.Remove(product);
        await db.SaveChangesAsync();
        urls.ForEach(images.Delete);
        return ServiceResult<string>.Success($"{product.Name} was deleted.");
    }

    private async Task<string?> ValidateAsync(ProductFormViewModel form)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == form.CategoryId))
        {
            return "Choose a category.";
        }

        var sku = form.Sku.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(p => p.Sku == sku && p.Id != form.Id))
        {
            return "Another product already uses this SKU.";
        }

        var kept = await db.ProductImages.CountAsync(i => i.ProductId == form.Id && !form.RemoveImageIds.Contains(i.Id));
        if (kept + form.NewImages.Count > uploadOptions.Value.MaxImagesPerProduct)
        {
            return $"A product can have up to {uploadOptions.Value.MaxImagesPerProduct} images.";
        }

        foreach (var file in form.NewImages)
        {
            if (await images.ValidateAsync(file) is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    private static Product NewProduct(ProductFormViewModel form, string name, string adminId, DateTime now)
    {
        var product = new Product
        {
            Name = name, Slug = "", Sku = "", Description = "",
            StockQuantity = form.InitialStock,
            CreatedAtUtc = now
        };

        if (form.InitialStock > 0)
        {
            product.StockMovements.Add(new StockMovement
            {
                QuantityChange = form.InitialStock,
                Reason = StockMovementReason.InitialStock,
                CreatedByUserId = adminId,
                CreatedAtUtc = now
            });
        }

        return product;
    }

    private async Task<string> UniqueSlugAsync(string name, int productId)
    {
        var baseSlug = SlugGenerator.Create(name);
        var slug = baseSlug;
        for (var number = 2; await db.Products.AnyAsync(p => p.Slug == slug && p.Id != productId); number++)
        {
            slug = $"{baseSlug}-{number}";
        }

        return slug;
    }

    private List<string> RemoveImages(Product product, List<int> imageIds)
    {
        var removed = product.Images.Where(i => imageIds.Contains(i.Id)).ToList();
        foreach (var image in removed)
        {
            product.Images.Remove(image);
            db.ProductImages.Remove(image);
        }

        return removed.Select(i => i.Url).ToList();
    }

    private async Task<List<string>> AddImagesAsync(Product product, ProductFormViewModel form)
    {
        var urls = new List<string>();
        foreach (var file in form.NewImages)
        {
            var url = await images.SaveAsync(file);
            urls.Add(url);
            product.Images.Add(new ProductImage { Url = url, SortOrder = int.MaxValue });
        }

        return urls;
    }

    private static void OrderImages(Product product, int? mainImageId)
    {
        var ordered = product.Images
            .OrderByDescending(i => i.Id != 0 && i.Id == mainImageId)
            .ThenBy(i => i.SortOrder)
            .ToList();

        for (var position = 0; position < ordered.Count; position++)
        {
            ordered[position].SortOrder = position;
        }
    }
}
