using System.ComponentModel.DataAnnotations;
using Quire.Web.Models;

namespace Quire.Web.ViewModels;

public class CartLineViewModel
{
    public int ProductId { get; init; }
    public required string Name { get; init; }
    public required string Slug { get; init; }
    public string? ImageUrl { get; init; }
    public decimal UnitPrice { get; init; }
    public int Quantity { get; init; }
    public int StockQuantity { get; init; }
    public bool IsAvailable { get; init; }

    public decimal LineTotal => UnitPrice * Quantity;

    /// <summary>Explains why this line blocks checkout, or null when it is fine.</summary>
    public string? Problem =>
        !IsAvailable ? "No longer sold. Remove it to continue."
        : StockQuantity == 0 ? "Out of stock. Remove it to continue."
        : StockQuantity < Quantity ? $"Only {StockQuantity} left. Lower the quantity to continue."
        : null;
}

public record OrderTotals(decimal Subtotal, decimal DeliveryFee)
{
    public decimal Total => Subtotal + DeliveryFee;
}

public record CartViewModel(
    IReadOnlyList<CartLineViewModel> Lines,
    OrderTotals Totals,
    decimal FreeDeliveryThreshold,
    int MaxQuantityPerItem)
{
    public bool IsEmpty => Lines.Count == 0;
    public bool CanCheckOut => !IsEmpty && Lines.All(l => l.Problem is null);
}

public class CheckoutViewModel
{
    [Required(ErrorMessage = "Choose a delivery address.")]
    [Display(Name = "Delivery address")]
    public int? AddressId { get; set; }

    [StringLength(300)]
    [Display(Name = "Note for the courier (optional)")]
    public string? Note { get; set; }

    /// <summary>
    /// The total the customer was looking at. It is only compared with the total the server
    /// calculates, so a price change is noticed. It is never used to charge the customer.
    /// </summary>
    public decimal ExpectedTotal { get; set; }

    // Display only; filled by the controller, never read from the form.
    public CartViewModel? Cart { get; set; }
    public IReadOnlyList<Address> Addresses { get; set; } = [];
}

public record OrderSummaryViewModel(
    string OrderNumber,
    DateTime PlacedAtUtc,
    OrderStatus Status,
    PaymentStatus PaymentStatus,
    int ItemCount,
    decimal Total,
    string CustomerName,
    string CustomerEmail);

public record OrderLineViewModel(
    string ProductName, string Sku, string ProductSlug, string? ImageUrl, decimal UnitPrice, int Quantity)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

public record OrderEventViewModel(OrderStatus Status, DateTime ChangedAtUtc, string? Note, string? ChangedBy);

public class OrderDetailsViewModel
{
    public required string OrderNumber { get; init; }
    public DateTime PlacedAtUtc { get; init; }
    public OrderStatus Status { get; init; }
    public string? CustomerNote { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DeliveryFee { get; init; }
    public decimal Total { get; init; }
    public required DeliveryAddress DeliveryAddress { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public PaymentStatus PaymentStatus { get; init; }
    public DateTime? PaidAtUtc { get; init; }
    public required string CustomerId { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerEmail { get; init; }
    public IReadOnlyList<OrderLineViewModel> Lines { get; init; } = [];
    public IReadOnlyList<OrderEventViewModel> History { get; init; } = [];

    public bool CanCustomerCancel => Services.OrderWorkflow.CustomerCanCancel(Status);
}
