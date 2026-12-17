using System.ComponentModel.DataAnnotations;

namespace Quire.Web.Configurations.Options;

/// <summary>Business settings, read from the "Shop" section of appsettings.json.</summary>
public class ShopOptions
{
    public const string SectionName = "Shop";

    [Required]
    public string CurrencySymbol { get; set; } = "$";

    [Range(0, 100_000)]
    public decimal DeliveryFee { get; set; }

    /// <summary>Orders at or above this subtotal are delivered free. Zero turns the offer off.</summary>
    [Range(0, 10_000_000)]
    public decimal FreeDeliveryThreshold { get; set; }

    [Range(1, 1000)]
    public int MaxQuantityPerItem { get; set; } = 20;
}
