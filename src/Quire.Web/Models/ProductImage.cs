namespace Quire.Web.Models;

public class ProductImage
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>Site-relative URL. The file itself is on disk, not in the database.</summary>
    public required string Url { get; set; }

    /// <summary>The image with the lowest order is the main one.</summary>
    public int SortOrder { get; set; }
}
