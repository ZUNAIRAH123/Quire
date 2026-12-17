using Microsoft.EntityFrameworkCore;
using Quire.Tests.Infrastructure;
using Quire.Web.Models;

namespace Quire.Tests.Integration;

/// <summary>Checks that the database refuses bad data by itself, even if application code has a bug.</summary>
public class DatabaseTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    [Fact]
    public async Task Stock_can_never_become_negative()
    {
        var product = await store.AddProductAsync(stock: 1);
        await Assert.ThrowsAnyAsync<Exception>(() => store.WithDbAsync(db => db.Products.Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, -1))));
        Assert.Equal(1, await store.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task Foreign_keys_must_point_at_existing_rows() =>
        await Assert.ThrowsAsync<DbUpdateException>(() => store.WithDbAsync(db =>
        {
            db.ProductImages.Add(new ProductImage { ProductId = 999_999, Url = "/images/none.svg" });
            return db.SaveChangesAsync();
        }));

    [Fact]
    public async Task A_category_with_products_cannot_be_deleted()
    {
        var product = await store.AddProductAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => store.WithDbAsync(db =>
            db.Categories.Where(c => c.Id == product.CategoryId).ExecuteDeleteAsync()));
    }

    [Fact]
    public async Task Skus_are_unique()
    {
        var product = await store.AddProductAsync();
        await Assert.ThrowsAsync<DbUpdateException>(() => store.WithDbAsync(db =>
        {
            db.Products.Add(new Product
            {
                CategoryId = product.CategoryId, Name = "Copy", Slug = "copy", Sku = product.Sku, Description = "Copy", Price = 1
            });
            return db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task A_rating_must_be_between_one_and_five()
    {
        var product = await store.AddProductAsync();
        var customer = await store.RegisterCustomerAsync();
        await Assert.ThrowsAsync<DbUpdateException>(() => store.WithDbAsync(async db =>
        {
            var userId = await db.Users.Where(u => u.Email == customer.Email).Select(u => u.Id).SingleAsync();
            db.Reviews.Add(new Review { ProductId = product.Id, UserId = userId, Rating = 6, Title = "Too good", Comment = "Six stars" });
            return await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Deleting_a_product_deletes_its_images_and_stock_history()
    {
        var product = await store.AddProductAsync();
        await store.WithDbAsync(db =>
        {
            db.ProductImages.Add(new ProductImage { ProductId = product.Id, Url = "/images/a.svg" });
            db.StockMovements.Add(new StockMovement { ProductId = product.Id, QuantityChange = 1, CreatedAtUtc = DateTime.UtcNow });
            return db.SaveChangesAsync();
        });

        await store.WithDbAsync(db => db.Products.Where(p => p.Id == product.Id).ExecuteDeleteAsync());

        Assert.False(await store.WithDbAsync(db => db.ProductImages.AnyAsync(i => i.ProductId == product.Id)));
        Assert.False(await store.WithDbAsync(db => db.StockMovements.AnyAsync(m => m.ProductId == product.Id)));
    }

    [Fact]
    public async Task The_roles_are_created_with_the_database() =>
        Assert.Equal([AppRoles.Admin, AppRoles.Customer],
            await store.WithDbAsync(db => db.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync()));
}
