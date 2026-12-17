using System.Net;
using Quire.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Quire.Tests.Integration;

public class CatalogTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    [Fact]
    public async Task Products_can_be_searched_filtered_and_sorted()
    {
        await store.AddProductAsync("Azure ink", 8m, category: "Ink");
        await store.AddProductAsync("Violet ink", 12m, category: "Ink");
        await store.AddProductAsync("Azure ruler", 110m, stock: 0, category: "Tools");
        var browser = store.OpenBrowser();

        var search = await browser.GetPageAsync("/products?search=Azure");
        Assert.Contains("Azure ink", search);
        Assert.Contains("Azure ruler", search);
        Assert.DoesNotContain("Violet ink", search);

        var category = await browser.GetPageAsync("/products?category=ink");
        Assert.DoesNotContain("Azure ruler", category);

        var price = await browser.GetPageAsync("/products?category=ink&minPrice=10&maxPrice=20");
        Assert.Contains("Violet ink", price);
        Assert.DoesNotContain("Azure ink", price);

        var inStock = await browser.GetPageAsync("/products?search=Azure&inStockOnly=true");
        Assert.DoesNotContain("Azure ruler", inStock);

        // 8, 12, 110: a text comparison would wrongly put 110 before 12.
        var cheapestFirst = await browser.GetPageAsync("/products?sort=PriceLowToHigh");
        Assert.True(cheapestFirst.IndexOf("Azure ink", StringComparison.Ordinal) < cheapestFirst.IndexOf("Violet ink", StringComparison.Ordinal));
        Assert.True(cheapestFirst.IndexOf("Violet ink", StringComparison.Ordinal) < cheapestFirst.IndexOf("Azure ruler", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/products?page=-5")]
    [InlineData("/products?page=99999")]
    [InlineData("/products?minPrice=-1")]
    [InlineData("/products?minPrice=abc&sort=nonsense")]
    public async Task Strange_filter_values_do_not_break_the_page(string url) =>
        Assert.Equal(HttpStatusCode.OK, (await store.OpenBrowser().GetAsync(url)).StatusCode);

    [Fact]
    public async Task The_details_page_shows_price_and_availability()
    {
        var product = await store.AddProductAsync("Linen journal", 21.5m, stock: 2);
        var page = await store.OpenBrowser().GetPageAsync($"/products/{product.Slug}");

        Assert.Contains("Linen journal", page);
        Assert.Contains("$21.50", page);
        Assert.Contains("Only 2 left", page);
    }

    [Fact]
    public async Task Hidden_products_and_unknown_addresses_give_not_found()
    {
        var product = await store.AddProductAsync();
        await store.WithDbAsync(db => db.Products.Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false)));
        var browser = store.OpenBrowser();

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/products/{product.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/products/does-not-exist")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/no/such/page/here")).StatusCode);
    }
}
