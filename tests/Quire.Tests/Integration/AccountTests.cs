using System.Net;
using Microsoft.EntityFrameworkCore;
using Quire.Tests.Infrastructure;
using Quire.Web.Models;

namespace Quire.Tests.Integration;

public class AccountTests(StoreFactory store) : IClassFixture<StoreFactory>
{
    [Fact]
    public async Task A_new_customer_can_register_and_sign_in_again()
    {
        var browser = await store.RegisterCustomerAsync();
        Assert.Contains(browser.Email, await browser.GetPageAsync("/account/profile"));

        await browser.PostAsync("/", "/account/logout", []);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/account/profile")).StatusCode);

        var response = await browser.SignInAsync(browser.Email, StoreFactory.Password);
        Assert.Equal("/", response.Headers.Location?.ToString());
        Assert.Contains("Sam", await browser.GetPageAsync("/account/profile"));
    }

    [Fact]
    public async Task Passwords_are_stored_only_as_a_hash()
    {
        var browser = await store.RegisterCustomerAsync();
        var hash = await store.WithDbAsync(db =>
            db.Users.Where(u => u.Email == browser.Email).Select(u => u.PasswordHash).SingleAsync());

        Assert.NotNull(hash);
        Assert.DoesNotContain(StoreFactory.Password, hash);
        Assert.True(hash.Length > 60);
    }

    [Fact]
    public async Task An_empty_registration_form_is_rejected()
    {
        var response = await store.OpenBrowser().PostAsync("/account/register", "/account/register", []);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The First name field is required", page);
        Assert.Contains("The Email field is required", page);
    }

    [Theory]
    [InlineData("not-an-email", "long-enough-7", "valid e-mail")]
    [InlineData("short@example.com", "short7", "at least 10 characters")]
    [InlineData("nodigit@example.com", "onlylettershere", "one digit")]
    public async Task Invalid_emails_and_weak_passwords_are_rejected(string email, string password, string message)
    {
        var response = await store.OpenBrowser().PostAsync("/account/register", "/account/register", new()
        {
            ["FirstName"] = "A",
            ["LastName"] = "B",
            ["Email"] = email,
            ["Password"] = password,
            ["ConfirmPassword"] = password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
        Assert.False(await store.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task The_same_email_cannot_register_twice()
    {
        var first = await store.RegisterCustomerAsync();
        var response = await store.OpenBrowser().PostAsync("/account/register", "/account/register", new()
        {
            ["FirstName"] = "A",
            ["LastName"] = "B",
            ["Email"] = first.Email.ToUpperInvariant(),
            ["Password"] = StoreFactory.Password,
            ["ConfirmPassword"] = StoreFactory.Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("already taken", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registration_cannot_be_used_to_become_an_admin()
    {
        var browser = store.OpenBrowser();
        await browser.PostAsync("/account/register", "/account/register", new()
        {
            ["FirstName"] = "A",
            ["LastName"] = "B",
            ["Email"] = "sneaky@example.com",
            ["Password"] = StoreFactory.Password,
            ["ConfirmPassword"] = StoreFactory.Password,
            ["Role"] = AppRoles.Admin,
            ["Roles"] = AppRoles.Admin
        });

        var response = await browser.GetAsync("/admin");
        Assert.Contains("/account/accessdenied", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var customer = await store.RegisterCustomerAsync();
        var attacker = store.OpenBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await attacker.SignInAsync(customer.Email, "wrong-password-1")).StatusCode);
        }

        // Even the right password is refused now, with the same message as a wrong one.
        var response = await attacker.SignInAsync(customer.Email, StoreFactory.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("do not match", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Signing_in_never_redirects_to_another_website()
    {
        var customer = await store.RegisterCustomerAsync();
        var response = await store.OpenBrowser().SignInAsync(customer.Email, StoreFactory.Password, "https://evil.example/login");
        Assert.Equal("/", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task A_customer_can_update_details_and_change_password()
    {
        var browser = await store.RegisterCustomerAsync();
        await browser.PostAsync("/account/profile", "/account/profile", new()
        {
            ["FirstName"] = "Samira",
            ["LastName"] = "Reader",
            ["PhoneNumber"] = "5550199"
        });
        var page = await browser.GetPageAsync("/account/profile");
        Assert.Contains("Samira", page);
        Assert.Contains("5550199", page);

        var response = await browser.PostAsync("/account/changepassword", "/account/changepassword", new()
        {
            ["CurrentPassword"] = StoreFactory.Password,
            ["NewPassword"] = "another-long-one-8",
            ["ConfirmPassword"] = "another-long-one-8"
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var other = store.OpenBrowser();
        Assert.Equal(HttpStatusCode.OK, (await other.SignInAsync(browser.Email, StoreFactory.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await other.SignInAsync(browser.Email, "another-long-one-8")).StatusCode);
    }

    [Fact]
    public async Task The_first_address_becomes_the_default_and_can_be_edited()
    {
        var browser = await store.RegisterCustomerAsync();
        await browser.AddAddressAsync();
        var address = await store.WithDbAsync(db => db.Addresses.SingleAsync(a => a.User.Email == browser.Email));
        Assert.True(address.IsDefault);

        await browser.PostAsync($"/addresses/edit/{address.Id}", "/addresses/save", new()
        {
            ["Id"] = address.Id.ToString(),
            ["Label"] = "Office",
            ["RecipientName"] = "Sam Reader",
            ["PhoneNumber"] = "5550100",
            ["Line1"] = "99 New Road",
            ["City"] = "Springfield",
            ["PostalCode"] = "12345",
            ["Country"] = "Exampleland"
        });
        Assert.Contains("99 New Road", await browser.GetPageAsync("/addresses"));

        await browser.PostAsync("/addresses", $"/addresses/delete/{address.Id}", []);
        Assert.Contains("No saved addresses", await browser.GetPageAsync("/addresses"));
    }
}
