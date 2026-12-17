namespace Quire.Web.Models;

/// <summary>One cart per customer. Prices are never stored here; they are read from the product.</summary>
public class Cart
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<CartItem> Items { get; } = [];
}

public class CartItem
{
    public int Id { get; set; }
    public int CartId { get; set; }
    public Cart Cart { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Quantity { get; set; }
}
