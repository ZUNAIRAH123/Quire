using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quire.Tests.Infrastructure;
using Quire.Web.Models;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Tests.Integration;

public class AdminTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    // The first bytes of a PNG file, which is what the upload check looks at.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3, 4];

    private async Task<Dictionary<string, string>> ProductFormAsync(string name, string sku, string price = "15.00")
    {
        var categoryId = (await store.AddProductAsync()).CategoryId;
        return new Dictionary<string, string>
        {
            ["Id"] = "0",
            ["Name"] = name,
            ["Sku"] = sku,
            ["CategoryId"] = categoryId.ToString(),
            ["Description"] = "Created by an automated test.",
            ["Price"] = price,
            ["InitialStock"] = "7",
            ["LowStockThreshold"] = "2",
            ["IsActive"] = "true"
        };
    }

    [Fact]
    public async Task An_admin_can_create_edit_and_delete_a_product()
    {
        var admin = await store.SignInAsAdminAsync();
        var form = await ProductFormAsync("Cork notebook", "cork-1");
        var created = await admin.PostFilesAsync("/admin/products/create", "/admin/products/save", form, "NewImages", "cork.png", Png);
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var product = await store.WithDbAsync(db => db.Products.Include(p => p.Images).SingleAsync(p => p.Sku == "CORK-1"));
        Assert.Equal("cork-notebook", product.Slug);
        Assert.Equal(7, product.StockQuantity);
        var image = Assert.Single(product.Images);
        Assert.Matches("^/media/[0-9a-f]{32}\\.png$", image.Url);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(image.Url)).StatusCode);

        form["Id"] = product.Id.ToString();
        form["EditToken"] = product.EditToken.ToString();
        form["Price"] = "18.75";
        await admin.PostAsync($"/admin/products/edit/{product.Id}", "/admin/products/save", form);
        Assert.Contains("$18.75", await store.OpenBrowser().GetPageAsync("/products/cork-notebook"));

        await admin.PostAsync("/admin/products", $"/admin/products/delete/{product.Id}", []);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/products/cork-notebook")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(image.Url)).StatusCode);
    }

    [Theory]
    [InlineData("Price", "-5", "must be between")]
    [InlineData("Price", "0", "must be between")]
    [InlineData("Price", "", "Price field is required")]
    [InlineData("Name", "", "Name field is required")]
    [InlineData("InitialStock", "-1", "Opening stock must be between")]
    [InlineData("CategoryId", "", "Choose a category")]
    public async Task Invalid_product_details_are_refused(string field, string value, string message)
    {
        var admin = await store.SignInAsAdminAsync();
        var form = await ProductFormAsync("Bad product", "BAD-1");
        form[field] = value;

        var response = await admin.PostAsync("/admin/products/create", "/admin/products/save", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
        Assert.False(await store.WithDbAsync(db => db.Products.AnyAsync(p => p.Sku == "BAD-1")));
    }

    [Fact]
    public async Task A_web_page_renamed_to_an_image_is_refused()
    {
        var admin = await store.SignInAsAdminAsync();
        var form = await ProductFormAsync("Trojan notebook", "TROJAN-1");
        var response = await admin.PostFilesAsync("/admin/products/create", "/admin/products/save", form,
            "NewImages", "../../evil.png", "<html><script>alert(1)</script></html>"u8.ToArray());

        Assert.Contains("JPG, PNG or WebP image", await response.Content.ReadAsStringAsync());
        Assert.False(await store.WithDbAsync(db => db.Products.AnyAsync(p => p.Sku == "TROJAN-1")));
    }

    [Fact]
    public async Task Two_admins_cannot_overwrite_each_other()
    {
        var admin = await store.SignInAsAdminAsync();
        var form = await ProductFormAsync("Shared notebook", "SHARED-1");
        await admin.PostAsync("/admin/products/create", "/admin/products/save", form);
        var product = await store.WithDbAsync(db => db.Products.SingleAsync(p => p.Sku == "SHARED-1"));
        form["Id"] = product.Id.ToString();
        form["EditToken"] = product.EditToken.ToString();

        form["Price"] = "20.00";
        var first = await admin.PostAsync("/admin/products", "/admin/products/save", form);
        form["Price"] = "30.00";
        var second = await admin.PostAsync("/admin/products", "/admin/products/save", form);

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Contains("Another admin changed this product", await second.Content.ReadAsStringAsync());
        Assert.Equal(20m, await store.WithDbAsync(db => db.Products.Where(p => p.Id == product.Id).Select(p => p.Price).SingleAsync()));
    }

    [Fact]
    public async Task A_sold_product_is_archived_and_the_order_keeps_its_details()
    {
        var product = await store.AddProductAsync("Classic diary", 19m);
        var customer = await store.RegisterCustomerAsync();
        var orderNumber = await customer.BuyAsync(product.Id);
        var admin = await store.SignInAsAdminAsync();

        await admin.PostAsync("/admin/products", $"/admin/products/delete/{product.Id}", []);

        Assert.False(await store.WithDbAsync(db => db.Products.Where(p => p.Id == product.Id).Select(p => p.IsActive).SingleAsync()));
        Assert.Contains("Classic diary", await customer.GetPageAsync($"/orders/details/{orderNumber}"));
    }

    [Fact]
    public async Task Categories_can_be_managed_but_not_deleted_while_in_use()
    {
        var admin = await store.SignInAsAdminAsync();
        Dictionary<string, string> Form(string name, int id = 0) => new() { ["Id"] = id.ToString(), ["Name"] = name, ["IsActive"] = "true" };

        await admin.PostAsync("/admin/categories/create", "/admin/categories/save", Form("Gift Wrap"));
        var category = await store.WithDbAsync(db => db.Categories.SingleAsync(c => c.Slug == "gift-wrap"));
        var duplicate = await admin.PostAsync("/admin/categories/create", "/admin/categories/save", Form("Gift Wrap"));
        Assert.Contains("already exists", await duplicate.Content.ReadAsStringAsync());

        await admin.PostAsync("/admin/categories/create", "/admin/categories/save", Form("Gift Paper", category.Id));
        Assert.Contains("Gift Paper", await admin.GetPageAsync("/admin/categories"));

        var used = await store.AddProductAsync(category: "Gift Paper");
        await admin.PostAsync("/admin/categories", $"/admin/categories/delete/{category.Id}", []);
        Assert.Contains("still has products", await admin.GetPageAsync("/admin/categories"));

        await store.WithDbAsync(db => db.Products.Where(p => p.Id == used.Id).ExecuteDeleteAsync());
        await admin.PostAsync("/admin/categories", $"/admin/categories/delete/{category.Id}", []);
        Assert.False(await store.WithDbAsync(db => db.Categories.AnyAsync(c => c.Id == category.Id)));
    }

    [Fact]
    public async Task Stock_adjustments_are_recorded_and_cannot_go_below_zero()
    {
        var product = await store.AddProductAsync(stock: 5);
        var admin = await store.SignInAsAdminAsync();
        Task<HttpResponseMessage> Adjust(string change, string reason) => admin.PostAsync(
            $"/admin/inventory/details/{product.Id}", "/admin/inventory/adjust", new()
            {
                ["Adjustment.ProductId"] = product.Id.ToString(),
                ["Adjustment.QuantityChange"] = change,
                ["Adjustment.Reason"] = reason,
                ["Adjustment.Note"] = "Counted by hand"
            });

        await Adjust("10", "Restock");
        Assert.Equal(15, await store.StockOfAsync(product.Id));

        Assert.Contains("make the stock negative", await (await Adjust("-16", "Damaged")).Content.ReadAsStringAsync());
        Assert.Contains("Choose a valid reason", await (await Adjust("1", "OrderCancelled")).Content.ReadAsStringAsync());
        Assert.Equal(15, await store.StockOfAsync(product.Id));
        Assert.Contains("Counted by hand", await admin.GetPageAsync($"/admin/inventory/details/{product.Id}"));
    }

    [Fact]
    public async Task Delivery_marks_the_payment_as_paid_and_counts_as_a_sale()
    {
        var product = await store.AddProductAsync("Report notebook", 60m, stock: 10);
        var customer = await store.RegisterCustomerAsync();
        var orderNumber = await customer.BuyAsync(product.Id, 2);
        var admin = await store.SignInAsAdminAsync();

        // Skipping ahead is refused by the workflow.
        await admin.ChangeStatusAsync(orderNumber, "Delivered");
        Assert.Contains("cannot be changed to Delivered", await admin.GetPageAsync($"/admin/orders/details/{orderNumber}"));

        await admin.ChangeStatusAsync(orderNumber, "Confirmed", "Processing", "Shipped", "Delivered");
        Assert.Contains("Delivered", await customer.GetPageAsync($"/orders/details/{orderNumber}"));

        var report = await store.WithServicesAsync(services =>
            services.GetRequiredService<IReportService>().GetSalesReportAsync(new ReportFilter()));
        Assert.Equal(120m, report.TotalSales);
        Assert.Equal(1, report.DeliveredOrders);
        Assert.Equal(30, report.Daily.Count);
        var row = Assert.Single(report.Products);
        Assert.Equal(("Report notebook", 2, 120m), (row.ProductName, row.UnitsSold, row.Sales));
        Assert.Equal(1, report.Statuses.Single(s => s.Status == OrderStatus.Delivered).Orders);

        Assert.Contains("$120.00", await admin.GetPageAsync("/admin"));
        Assert.Contains("\"Report notebook\",\"", await admin.GetPageAsync("/admin/reports/export"));
    }

    [Fact]
    public async Task Exported_text_cannot_run_as_a_spreadsheet_formula()
    {
        var csv = await store.WithServicesAsync(services => Task.FromResult(services.GetRequiredService<IReportService>().ToCsv(
            new SalesReportViewModel(default, default, [], [new ProductSalesViewModel("=cmd|' /C calc'!A0", "X", 1, 1m)], []))));
        Assert.Contains("\"'=cmd", csv);
    }
}
