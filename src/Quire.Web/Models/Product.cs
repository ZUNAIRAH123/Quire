namespace Quire.Web.Models;

public class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public required string Name { get; set; }
    public required string Slug { get; set; }

    /// <summary>Stock keeping unit: the code printed on the shelf label.</summary>
    public required string Sku { get; set; }

    public required string Description { get; set; }
    public decimal Price { get; set; }

    /// <summary>
    /// Units on hand. Only the order and inventory services change this, always with a single
    /// conditional UPDATE, and every change is recorded as a <see cref="StockMovement"/>.
    /// </summary>
    public int StockQuantity { get; set; }

    public int LowStockThreshold { get; set; }

    /// <summary>Inactive products are hidden from shoppers but stay linked to old orders.</summary>
    public bool IsActive { get; set; } = true;

    public bool IsFeatured { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Changes on every edit so that two admins cannot silently overwrite each other.</summary>
    public Guid EditToken { get; set; } = Guid.NewGuid();

    public ICollection<ProductImage> Images { get; } = [];
    public ICollection<Review> Reviews { get; } = [];
    public ICollection<StockMovement> StockMovements { get; } = [];
}
