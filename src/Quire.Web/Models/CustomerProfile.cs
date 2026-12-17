namespace Quire.Web.Models;

public class CustomerProfile
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
