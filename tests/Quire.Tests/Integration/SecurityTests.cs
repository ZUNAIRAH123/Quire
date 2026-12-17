using System.Net;
using Microsoft.EntityFrameworkCore;
using Quire.Tests.Infrastructure;

namespace Quire.Tests.Integration;

public class SecurityTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    [Theory]
    [InlineData("/admin")]
    [InlineData("/admin/products")]
    [InlineData("/admin/categories")]
    [InlineData("/admin/inventory")]
    [InlineData("/admin/orders")]
    [InlineData("/admin/customers")]
    [InlineData("/admin/reviews")]
    [InlineData("/admin/reports")]
    [InlineData("/admin/reports/export")]
    public async Task Admin_pages_are_closed_to_visitors_and_customers(string url)
    {
        var visitor = await store.OpenBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, visitor.StatusCode);
        Assert.Contains("/account/login", visitor.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        var customer = await (await store.RegisterCustomerAsync()).GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, customer.StatusCode);
        Assert.Contains("/account/accessdenied", customer.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        var admin = await (await store.SignInAsAdminAsync()).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    [Theory]
    [InlineData("/cart")]
    [InlineData("/checkout")]
    [InlineData("/orders")]
    [InlineData("/addresses")]
    [InlineData("/account/profile")]
    public async Task Personal_pages_need_a_signed_in_user(string url)
    {
        var response = await store.OpenBrowser().GetAsync(url);
        Assert.Contains("/account/login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_form_without_the_anti_forgery_token_is_rejected()
    {
        var product = await store.AddProductAsync();
        var browser = await store.RegisterCustomerAsync();
        var response = await browser.PostWithoutTokenAsync("/cart/add", new()
        {
            ["productId"] = product.Id.ToString(),
            ["quantity"] = "1"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Your cart is empty", await browser.GetPageAsync("/cart"));
    }

    [Fact]
    public async Task Customers_cannot_see_or_change_each_others_data()
    {
        var product = await store.AddProductAsync();
        var owner = await store.RegisterCustomerAsync();
        var orderNumber = await owner.BuyAsync(product.Id);
        var addressId = await store.WithDbAsync(db =>
            db.Addresses.Where(a => a.User.Email == owner.Email).Select(a => a.Id).SingleAsync());

        var stranger = await store.RegisterCustomerAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/orders/details/{orderNumber}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/addresses/edit/{addressId}")).StatusCode);

        await stranger.PostAsync("/account/profile", $"/orders/cancel/{orderNumber}", []);
        await stranger.PostAsync("/account/profile", $"/addresses/delete/{addressId}", []);
        Assert.Contains("Cancel this order", await owner.GetPageAsync($"/orders/details/{orderNumber}"));
        Assert.Contains("12 Paper Street", await owner.GetPageAsync("/addresses"));

        // Nor can a stranger have an order sent to somebody else's saved address.
        await stranger.AddToCartAsync(product.Id);
        var response = await stranger.PlaceOrderAsync(addressId.ToString(), "14.50");
        Assert.Contains("one of your saved delivery addresses", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Text_from_users_is_shown_as_text_and_never_runs()
    {
        await store.AddProductAsync();
        var response = await store.OpenBrowser().GetAsync("/products?search=%3Cscript%3Ealert(1)%3C/script%3E");
        var html = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task Search_text_cannot_change_the_sql()
    {
        await store.AddProductAsync();
        var page = await store.OpenBrowser().GetPageAsync("/products?search=" + Uri.EscapeDataString("'; DROP TABLE Products; --"));
        Assert.Contains("Nothing matches", page);
        Assert.True(await store.WithDbAsync(db => db.Products.AnyAsync()));
    }

    [Fact]
    public async Task Responses_carry_the_security_headers()
    {
        var response = await store.OpenBrowser().GetAsync("/account/login");

        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("unsafe", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.All(response.Headers.GetValues("Set-Cookie"), cookie =>
        {
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task Deactivating_a_customer_blocks_sign_in_and_admins_are_protected()
    {
        var customer = await store.RegisterCustomerAsync();
        var admin = await store.SignInAsAdminAsync();
        var ids = await store.WithDbAsync(db => db.Users
            .Where(u => u.Email == customer.Email || u.Email == StoreFactory.AdminEmail)
            .ToDictionaryAsync(u => u.Email!, u => u.Id));
        var customerId = ids[customer.Email];

        await admin.PostAsync($"/admin/customers/details/{customerId}", $"/admin/customers/setdeactivated/{customerId}",
            new() { ["deactivated"] = "true" });
        Assert.Equal(HttpStatusCode.OK, (await store.OpenBrowser().SignInAsync(customer.Email, StoreFactory.Password)).StatusCode);

        var adminId = ids[StoreFactory.AdminEmail];
        var response = await admin.PostAsync("/admin/customers", $"/admin/customers/setdeactivated/{adminId}",
            new() { ["deactivated"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await admin.PostAsync($"/admin/customers/details/{customerId}", $"/admin/customers/setdeactivated/{customerId}",
            new() { ["deactivated"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, (await store.OpenBrowser().SignInAsync(customer.Email, StoreFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task Health_checks_report_that_the_database_is_reachable()
    {
        Assert.Equal("Healthy", await store.OpenBrowser().GetPageAsync("/health/live"));
        Assert.Equal("Healthy", await store.OpenBrowser().GetPageAsync("/health/ready"));
    }
}
