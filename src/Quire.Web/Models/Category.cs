namespace Quire.Web.Models;

public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>The URL-friendly form of the name, for example "pens-and-ink".</summary>
    public required string Slug { get; set; }

    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Product> Products { get; } = [];
}
