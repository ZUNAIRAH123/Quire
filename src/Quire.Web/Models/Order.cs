namespace Quire.Web.Models;

public class Order
{
    public int Id { get; set; }

    /// <summary>The unique number shown to customers, for example QR-261216-7F3KM9.</summary>
    public required string OrderNumber { get; set; }

    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTime PlacedAtUtc { get; set; }
    public string? CustomerNote { get; set; }

    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal Total { get; set; }

    public required DeliveryAddress DeliveryAddress { get; set; }

    public Payment Payment { get; set; } = null!;
    public ICollection<OrderItem> Items { get; } = [];
    public ICollection<OrderStatusHistory> History { get; } = [];
}

/// <summary>
/// A copy of the address at the moment of purchase, stored in columns on the Orders table.
/// This is deliberate history, not duplicated data: the saved address may later change or be deleted.
/// </summary>
public class DeliveryAddress
{
    public required string RecipientName { get; set; }
    public required string PhoneNumber { get; set; }
    public required string Line1 { get; set; }
    public string? Line2 { get; set; }
    public required string City { get; set; }
    public string? Region { get; set; }
    public required string PostalCode { get; set; }
    public required string Country { get; set; }
}

/// <summary>One line of an order, with the product name and price as they were when it was placed.</summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public required string ProductName { get; set; }
    public required string Sku { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}

/// <summary>One row per status change. This is what the customer's tracking timeline shows.</summary>
public class OrderStatusHistory
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public OrderStatus Status { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public string? ChangedByUserId { get; set; }
    public ApplicationUser? ChangedByUser { get; set; }
    public string? Note { get; set; }
}
