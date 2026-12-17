namespace Quire.Web.Models;

public enum OrderStatus
{
    Pending,
    Confirmed,
    Processing,
    Shipped,
    Delivered,
    Cancelled
}

public enum PaymentMethod
{
    CashOnDelivery
}

public enum PaymentStatus
{
    /// <summary>Cash has not been collected yet.</summary>
    Pending,

    /// <summary>The courier collected the cash on delivery.</summary>
    Paid,

    /// <summary>The order was cancelled, so nothing is owed.</summary>
    Cancelled
}

public enum StockMovementReason
{
    InitialStock,
    Restock,
    Correction,
    Damaged,
    OrderPlaced,
    OrderCancelled
}
