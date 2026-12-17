using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Quire.Web.Configurations;
using Quire.Web.Models;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Controllers;

public class AccountController(
    IAccountService accounts,
    SignInManager<ApplicationUser> signIn,
    UserManager<ApplicationUser> users,
    ILogger<AccountController> logger) : StoreController
{
    [HttpGet]
    public IActionResult Register(string? returnUrl = null) =>
        signIn.IsSignedIn(User) ? Redirect("/") : View(new RegisterViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (result, user) = await accounts.RegisterCustomerAsync(model);
        if (!result.Succeeded)
        {
            // The user name is the email address, so Identity reports the same duplicate twice.
            foreach (var error in result.Errors.Where(e => e.Code != nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        ShowSuccess($"Welcome to Quire, {model.FirstName.Trim()}!");
        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        signIn.IsSignedIn(User) ? Redirect("/") : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // lockoutOnFailure: five wrong passwords lock the account for 15 minutes.
        var result = await signIn.PasswordSignInAsync(
            model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            var user = await users.FindByEmailAsync(model.Email.Trim());
            var isAdmin = user is not null && await users.IsInRoleAsync(user, AppRoles.Admin);
            return RedirectToLocal(model.ReturnUrl, isAdmin ? "/admin" : "/");
        }

        if (result.IsLockedOut)
        {
            logger.LogWarning("A sign-in was refused because the account is locked");
        }

        // One message for a wrong email, a wrong password and a locked account, so that nobody
        // can use this page to find out which email addresses have an account.
        ModelState.AddModelError("", "That email and password do not match, or the account is temporarily locked. Please try again later.");
        return View(model);
    }

    // POST only: a link or image on another site must not be able to sign people out.
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return Redirect("/");
    }

    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
    {
        var profile = await accounts.GetProfileAsync(UserId, cancellationToken);
        return profile is null ? NotFound() : View(profile);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Email = User.Identity?.Name;
            return View(model);
        }

        await accounts.UpdateProfileAsync(UserId, model);
        ShowSuccess("Your details are saved.");
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }

        // Changing the password ends other sessions; this keeps the current one signed in.
        await signIn.RefreshSignInAsync(user);
        ShowSuccess("Your password was changed.");
        return RedirectToAction(nameof(Profile));
    }
}
