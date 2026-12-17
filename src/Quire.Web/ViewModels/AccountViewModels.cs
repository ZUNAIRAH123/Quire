using System.ComponentModel.DataAnnotations;

namespace Quire.Web.ViewModels;

public class RegisterViewModel
{
    [Required, StringLength(60), Display(Name = "First name")]
    public string FirstName { get; set; } = "";

    [Required, StringLength(60), Display(Name = "Last name")]
    public string LastName { get; set; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 10, ErrorMessage = "Use at least {2} characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class LoginViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(100), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Keep me signed in on this device")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required, StringLength(60), Display(Name = "First name")]
    public string FirstName { get; set; } = "";

    [Required, StringLength(60), Display(Name = "Last name")]
    public string LastName { get; set; } = "";

    [Phone, StringLength(20), Display(Name = "Phone number")]
    public string? PhoneNumber { get; set; }

    /// <summary>Shown on the page but never saved from the form.</summary>
    public string? Email { get; set; }
}

public class ChangePasswordViewModel
{
    [Required, StringLength(100), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 10, ErrorMessage = "Use at least {2} characters.")]
    [DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

public class AddressFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(30), Display(Name = "Name this address")]
    public string Label { get; set; } = "";

    [Required, StringLength(120), Display(Name = "Recipient's full name")]
    public string RecipientName { get; set; } = "";

    [Required, Phone, StringLength(20), Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = "";

    [Required, StringLength(150), Display(Name = "Street address")]
    public string Line1 { get; set; } = "";

    [StringLength(150), Display(Name = "Apartment, floor or landmark (optional)")]
    public string? Line2 { get; set; }

    [Required, StringLength(80)]
    public string City { get; set; } = "";

    [StringLength(80), Display(Name = "State or province (optional)")]
    public string? Region { get; set; }

    [Required, StringLength(12), Display(Name = "Postal code")]
    [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9 \-]{1,11}$", ErrorMessage = "Enter a valid postal code.")]
    public string PostalCode { get; set; } = "";

    [Required, StringLength(60)]
    public string Country { get; set; } = "";

    [Display(Name = "Use as my default address")]
    public bool IsDefault { get; set; }

    public string? ReturnUrl { get; set; }
}
