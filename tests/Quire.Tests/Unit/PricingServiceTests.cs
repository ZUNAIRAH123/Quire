using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Services;

namespace Quire.Tests.Unit;

public class PricingServiceTests
{
    private static PricingService Create(decimal freeFrom = 50m) => new(Options.Create(new ShopOptions
    {
        CurrencySymbol = "$",
        DeliveryFee = 4.50m,
        FreeDeliveryThreshold = freeFrom
    }));

    [Theory]
    [InlineData("20.00", "4.50", "24.50")]
    [InlineData("49.99", "4.50", "54.49")]
    [InlineData("50.00", "0", "50.00")]
    [InlineData("0", "0", "0")]
    public void Delivery_is_charged_below_the_free_delivery_threshold(string subtotal, string fee, string total)
    {
        var totals = Create().Calculate(decimal.Parse(subtotal));

        Assert.Equal(decimal.Parse(fee), totals.DeliveryFee);
        Assert.Equal(decimal.Parse(total), totals.Total);
    }

    [Fact]
    public void A_threshold_of_zero_turns_free_delivery_off() =>
        Assert.Equal(4.50m, Create(freeFrom: 0).Calculate(1000m).DeliveryFee);
}
