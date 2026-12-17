using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IPricingService
{
    OrderTotals Calculate(decimal subtotal);
    string Format(decimal amount);
}

/// <summary>The only place where delivery fees and totals are worked out.</summary>
public class PricingService(IOptions<ShopOptions> options) : IPricingService
{
    private readonly ShopOptions _store = options.Value;

    public OrderTotals Calculate(decimal subtotal)
    {
        var qualifiesForFreeDelivery =
            _store.FreeDeliveryThreshold > 0 && subtotal >= _store.FreeDeliveryThreshold;
        var fee = subtotal == 0 || qualifiesForFreeDelivery ? 0m : _store.DeliveryFee;
        return new OrderTotals(subtotal, fee);
    }

    public string Format(decimal amount) => $"{_store.CurrencySymbol}{amount:N2}";
}
