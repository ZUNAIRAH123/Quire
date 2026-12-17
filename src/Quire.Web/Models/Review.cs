namespace Quire.Web.Models;

public class Review
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public int Rating { get; set; }
    public required string Title { get; set; }
    public required string Comment { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Set by an admin. Hidden reviews are not shown and do not count towards the rating.</summary>
    public bool IsHidden { get; set; }
}
