using System.Net;
using System.Text.RegularExpressions;

namespace Quire.Tests.Infrastructure;

/// <summary>
/// Behaves like a customer's browser: it keeps cookies, reads the anti-forgery token from a page
/// and sends it back with the form.
/// </summary>
public partial class TestBrowser(HttpClient client)
{
    public string Email { get; set; } = "";

    public Task<HttpResponseMessage> GetAsync(string url) => client.GetAsync(url);

    public async Task<string> GetPageAsync(string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    public async Task<HttpResponseMessage> PostAsync(string formPage, string action, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await ReadTokenAsync(formPage);
        return await client.PostAsync(action, new FormUrlEncodedContent(fields));
    }

    public async Task<HttpResponseMessage> PostFilesAsync(
        string formPage, string action, Dictionary<string, string> fields, string fileField, string fileName, byte[] file)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(await ReadTokenAsync(formPage)), "__RequestVerificationToken" },
            { new ByteArrayContent(file), fileField, fileName }
        };
        foreach (var (name, value) in fields)
        {
            content.Add(new StringContent(value), name);
        }

        return await client.PostAsync(action, content);
    }

    public Task<HttpResponseMessage> PostWithoutTokenAsync(string action, Dictionary<string, string> fields) =>
        client.PostAsync(action, new FormUrlEncodedContent(fields));

    public Task<HttpResponseMessage> SignInAsync(string email, string password, string? returnUrl = null) =>
        PostAsync("/account/login", "/account/login", new()
        {
            ["Email"] = email,
            ["Password"] = password,
            ["ReturnUrl"] = returnUrl ?? ""
        });

    public Task<HttpResponseMessage> AddToCartAsync(int productId, int quantity = 1) =>
        PostAsync("/account/profile", "/cart/add", new()
        {
            ["productId"] = productId.ToString(),
            ["quantity"] = quantity.ToString()
        });

    public async Task AddAddressAsync()
    {
        var response = await PostAsync("/addresses/create", "/addresses/save", new()
        {
            ["Id"] = "0",
            ["Label"] = "Home",
            ["RecipientName"] = "Sam Reader",
            ["PhoneNumber"] = "5550100",
            ["Line1"] = "12 Paper Street",
            ["City"] = "Springfield",
            ["PostalCode"] = "12345",
            ["Country"] = "Exampleland"
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>Sends the checkout page back exactly as the browser would.</summary>
    public async Task<HttpResponseMessage> CheckOutAsync()
    {
        var page = await GetPageAsync("/checkout");
        return await PlaceOrderAsync(
            AddressIdPattern().Match(page).Groups[1].Value,
            ExpectedTotalPattern().Match(page).Groups[1].Value);
    }

    public Task<HttpResponseMessage> PlaceOrderAsync(string addressId, string expectedTotal) =>
        PostAsync("/account/profile", "/checkout", new()
        {
            ["AddressId"] = addressId,
            ["ExpectedTotal"] = expectedTotal
        });

    /// <summary>Adds the product, checks out and returns the new order number.</summary>
    public async Task<string> BuyAsync(int productId, int quantity = 1)
    {
        Assert.Equal("/cart", (await AddToCartAsync(productId, quantity)).Headers.Location?.ToString());
        await AddAddressAsync();
        var response = await CheckOutAsync();
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith("/orders/details/", location, StringComparison.OrdinalIgnoreCase);
        return location.Split('/')[^1].ToUpperInvariant();
    }

    public async Task ChangeStatusAsync(string orderNumber, params string[] statuses)
    {
        foreach (var status in statuses)
        {
            var response = await PostAsync(
                $"/admin/orders/details/{orderNumber}", $"/admin/orders/changestatus/{orderNumber}", new() { ["status"] = status });
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
    }

    private async Task<string> ReadTokenAsync(string url)
    {
        var match = TokenPattern().Match(await GetPageAsync(url));
        Assert.True(match.Success, $"No anti-forgery token was found on {url}");
        return match.Groups[1].Value;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    [GeneratedRegex("name=\"AddressId\" id=\"address-(\\d+)\"")]
    private static partial Regex AddressIdPattern();

    [GeneratedRegex("name=\"ExpectedTotal\" value=\"([^\"]+)\"")]
    private static partial Regex ExpectedTotalPattern();
}
