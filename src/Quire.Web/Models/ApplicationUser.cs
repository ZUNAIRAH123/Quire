using Microsoft.AspNetCore.Identity;

namespace Quire.Web.Models;

/// <summary>
/// The login account. Identity supplies the email, phone number, password hash and lockout columns;
/// personal details live in <see cref="CustomerProfile"/>.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public DateTime CreatedAtUtc { get; set; }

    public CustomerProfile? Profile { get; set; }
    public Cart? Cart { get; set; }
    public ICollection<Address> Addresses { get; } = [];
    public ICollection<Order> Orders { get; } = [];
    public ICollection<Review> Reviews { get; } = [];
}
