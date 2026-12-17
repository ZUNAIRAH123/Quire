namespace Quire.Web.Models;

/// <summary>An append-only ledger explaining every change to a product's stock.</summary>
public class StockMovement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>Positive when stock came in, negative when it went out.</summary>
    public int QuantityChange { get; set; }

    public StockMovementReason Reason { get; set; }
    public string? Note { get; set; }
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
