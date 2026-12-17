using System.Net;
using Microsoft.EntityFrameworkCore;
using Quire.Tests.Infrastructure;
using Quire.Web.Models;

namespace Quire.Tests.Integration;

public class ShoppingTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    [Fact]
    public async Task The_cart_adds_updates_totals_and_removes()
    {
        var product = await store.AddProductAsync("Grid pad", 10m, stock: 10);
        var browser = await store.RegisterCustomerAsync();

        await browser.AddToCartAsync(product.Id, 2);
        await browser.AddToCartAsync(product.Id, 1);
        var cart = await browser.GetPageAsync("/cart");
        Assert.Contains("$30.00", cart);
        Assert.Contains("$34.50", cart); // 30.00 plus 4.50 delivery

        await browser.PostAsync("/cart", "/cart/update", new() { ["productId"] = product.Id.ToString(), ["quantity"] = "5" });
        cart = await browser.GetPageAsync("/cart");
        Assert.Contains("$50.00", cart);
        Assert.Contains("Free", cart);

        await browser.PostAsync("/cart", "/cart/remove", new() { ["productId"] = product.Id.ToString() });
        Assert.Contains("Your cart is empty", await browser.GetPageAsync("/cart"));
    }

    [Theory]
    [InlineData("0", "at least 1")]
    [InlineData("-3", "at least 1")]
    [InlineData("4", "Only 3 in stock")]
    [InlineData("21", "up to 20")]
    [InlineData("2147483647", "up to 20")]
    [InlineData("two", "whole number")]
    public async Task Invalid_quantities_are_refused(string quantity, string message)
    {
        var product = await store.AddProductAsync(stock: 3);
        var browser = await store.RegisterCustomerAsync();
        await browser.PostAsync("/account/profile", "/cart/add", new()
        {
            ["productId"] = product.Id.ToString(),
            ["quantity"] = quantity
        });

        var cart = await browser.GetPageAsync("/cart");
        Assert.Contains(message, cart);
        Assert.Contains("Your cart is empty", cart);
    }

    [Fact]
    public async Task Placing_an_order_saves_it_takes_stock_and_empties_the_cart()
    {
        var product = await store.AddProductAsync("Dot pad", 12.25m, stock: 5);
        var browser = await store.RegisterCustomerAsync();
        var orderNumber = await browser.BuyAsync(product.Id, 2);

        Assert.Matches(@"^QR-\d{6}-[0-9A-HJKMNP-TV-Z]{6}$", orderNumber);
        Assert.Equal(3, await store.StockOfAsync(product.Id));
        Assert.Contains("Your cart is empty", await browser.GetPageAsync("/cart"));
        Assert.Contains(orderNumber, await browser.GetPageAsync("/orders"));

        var order = await store.WithDbAsync(db => db.Orders
            .Include(o => o.Items).Include(o => o.Payment).Include(o => o.History)
            .SingleAsync(o => o.OrderNumber == orderNumber));
        Assert.Equal(24.50m, order.Subtotal);
        Assert.Equal(4.50m, order.DeliveryFee);
        Assert.Equal(29.00m, order.Total);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(PaymentStatus.Pending, order.Payment.Status);
        Assert.Equal(29.00m, order.Payment.Amount);
        Assert.Equal("12 Paper Street", order.DeliveryAddress.Line1);
        Assert.Equal(12.25m, Assert.Single(order.Items).UnitPrice);
        Assert.Single(order.History);

        var movement = await store.WithDbAsync(db => db.StockMovements.SingleAsync(m => m.ProductId == product.Id));
        Assert.Equal(-2, movement.QuantityChange);
        Assert.Equal(StockMovementReason.OrderPlaced, movement.Reason);
    }

    [Fact]
    public async Task A_total_changed_in_the_browser_is_never_accepted()
    {
        var product = await store.AddProductAsync(price: 40m);
        var browser = await store.RegisterCustomerAsync();
        await browser.AddToCartAsync(product.Id);
        await browser.AddAddressAsync();
        var addressId = await store.WithDbAsync(db =>
            db.Addresses.Where(a => a.User.Email == browser.Email).Select(a => a.Id).SingleAsync());

        var response = await browser.PlaceOrderAsync(addressId.ToString(), "0.01");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("review the new total", await response.Content.ReadAsStringAsync());
        Assert.False(await store.WithDbAsync(db => db.Orders.AnyAsync(o => o.User.Email == browser.Email)));
        Assert.Equal(10, await store.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task An_order_is_refused_when_stock_ran_out_after_it_was_added_to_the_cart()
    {
        var plenty = await store.AddProductAsync(stock: 10);
        var scarce = await store.AddProductAsync(stock: 1);
        var slow = await store.RegisterCustomerAsync();
        await slow.AddToCartAsync(plenty.Id, 2);
        await slow.AddToCartAsync(scarce.Id);
        await slow.AddAddressAsync();

        var quick = await store.RegisterCustomerAsync();
        await quick.BuyAsync(scarce.Id);

        var addressId = await store.WithDbAsync(db =>
            db.Addresses.Where(a => a.User.Email == slow.Email).Select(a => a.Id).SingleAsync());
        await slow.PlaceOrderAsync(addressId.ToString(), "34.50");

        // Everything was rolled back, including the stock already taken for the first product.
        Assert.Equal(10, await store.StockOfAsync(plenty.Id));
        Assert.Equal(0, await store.StockOfAsync(scarce.Id));
        Assert.False(await store.WithDbAsync(db => db.Orders.AnyAsync(o => o.User.Email == slow.Email)));
        Assert.Contains("Out of stock", await slow.GetPageAsync("/cart"));
    }

    [Fact]
    public async Task The_last_unit_is_sold_only_once_when_customers_check_out_together()
    {
        var product = await store.AddProductAsync(price: 10m, stock: 1);
        var buyers = new List<(TestBrowser Browser, string AddressId)>();
        for (var i = 0; i < 4; i++)
        {
            var browser = await store.RegisterCustomerAsync();
            await browser.AddToCartAsync(product.Id);
            await browser.AddAddressAsync();
            buyers.Add((browser, (await store.WithDbAsync(db =>
                db.Addresses.Where(a => a.User.Email == browser.Email).Select(a => a.Id).SingleAsync())).ToString()));
        }

        await Task.WhenAll(buyers.Select(b => b.Browser.PlaceOrderAsync(b.AddressId, "14.50")));

        Assert.Equal(0, await store.StockOfAsync(product.Id));
        Assert.Equal(1, await store.WithDbAsync(db => db.OrderItems.CountAsync(i => i.ProductId == product.Id)));
    }

    [Fact]
    public async Task Clicking_place_order_twice_creates_one_order()
    {
        var product = await store.AddProductAsync(price: 10m, stock: 10);
        var browser = await store.RegisterCustomerAsync();
        await browser.AddToCartAsync(product.Id);
        await browser.AddAddressAsync();
        var addressId = (await store.WithDbAsync(db =>
            db.Addresses.Where(a => a.User.Email == browser.Email).Select(a => a.Id).SingleAsync())).ToString();

        await Task.WhenAll(browser.PlaceOrderAsync(addressId, "14.50"), browser.PlaceOrderAsync(addressId, "14.50"));

        Assert.Equal(1, await store.WithDbAsync(db => db.Orders.CountAsync(o => o.User.Email == browser.Email)));
        Assert.Equal(9, await store.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task Cancelling_returns_the_stock_exactly_once()
    {
        var product = await store.AddProductAsync(stock: 5);
        var browser = await store.RegisterCustomerAsync();
        var orderNumber = await browser.BuyAsync(product.Id, 2);

        await browser.PostAsync($"/orders/details/{orderNumber}", $"/orders/cancel/{orderNumber}", []);
        await browser.PostAsync($"/orders/details/{orderNumber}", $"/orders/cancel/{orderNumber}", []);

        Assert.Equal(5, await store.StockOfAsync(product.Id));
        var order = await store.WithDbAsync(db => db.Orders.Include(o => o.Payment).SingleAsync(o => o.OrderNumber == orderNumber));
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(PaymentStatus.Cancelled, order.Payment.Status);
    }

    [Fact]
    public async Task A_customer_cannot_cancel_once_packing_has_started()
    {
        var product = await store.AddProductAsync(stock: 5);
        var browser = await store.RegisterCustomerAsync();
        var orderNumber = await browser.BuyAsync(product.Id);
        await (await store.SignInAsAdminAsync()).ChangeStatusAsync(orderNumber, "Confirmed", "Processing");

        await browser.PostAsync($"/orders/details/{orderNumber}", $"/orders/cancel/{orderNumber}", []);

        Assert.Contains("already being prepared", await browser.GetPageAsync($"/orders/details/{orderNumber}"));
        Assert.Equal(4, await store.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task Only_a_customer_who_received_the_product_can_review_it()
    {
        var product = await store.AddProductAsync();
        var browser = await store.RegisterCustomerAsync();
        var orderNumber = await browser.BuyAsync(product.Id);
        Dictionary<string, string> Review(string rating, string title) => new()
        {
            ["ReviewForm.ProductId"] = product.Id.ToString(),
            ["ReviewForm.Rating"] = rating,
            ["ReviewForm.Title"] = title,
            ["ReviewForm.Comment"] = "The paper is smooth and nothing bleeds through."
        };
        var url = $"/products/{product.Slug}";

        await browser.PostAsync(url, url + "/review", Review("5", "Too early"));
        Assert.DoesNotContain("Too early", await browser.GetPageAsync(url));

        var admin = await store.SignInAsAdminAsync();
        await admin.ChangeStatusAsync(orderNumber, "Confirmed", "Processing", "Shipped", "Delivered");

        var invalid = await browser.PostAsync(url, url + "/review", Review("9", "Nine stars"));
        Assert.Contains("Choose a rating", await invalid.Content.ReadAsStringAsync());

        await browser.PostAsync(url, url + "/review", Review("4", "Lovely paper"));
        await browser.PostAsync(url, url + "/review", Review("5", "Even better later"));
        var page = await browser.GetPageAsync(url);
        Assert.Contains("Even better later", page);
        Assert.Contains("5.0 from 1 review", page);
        Assert.Contains("Sam R.", page);

        // The admin hides it, and it disappears for shoppers.
        var reviewId = await store.WithDbAsync(db => db.Reviews.Where(r => r.ProductId == product.Id).Select(r => r.Id).SingleAsync());
        await admin.PostAsync("/admin/reviews", $"/admin/reviews/sethidden/{reviewId}", new() { ["hidden"] = "true" });
        Assert.DoesNotContain("Even better later", await store.OpenBrowser().GetPageAsync(url));
    }
}
