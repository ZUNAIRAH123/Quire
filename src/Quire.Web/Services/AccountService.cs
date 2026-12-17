using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IAccountService
{
    Task<(IdentityResult Result, ApplicationUser User)> RegisterCustomerAsync(RegisterViewModel model);
    Task<ProfileViewModel?> GetProfileAsync(string userId, CancellationToken cancellationToken = default);
    Task UpdateProfileAsync(string userId, ProfileViewModel model);
}

public class AccountService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    TimeProvider clock) : IAccountService
{
    public async Task<(IdentityResult Result, ApplicationUser User)> RegisterCustomerAsync(RegisterViewModel model)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();

            var now = clock.GetUtcNow().UtcDateTime;
            var user = new ApplicationUser
            {
                UserName = model.Email.Trim(),
                Email = model.Email.Trim(),
                CreatedAtUtc = now,
                LockoutEnabled = true
            };
            user.Profile = new CustomerProfile
            {
                UserId = user.Id,
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                UpdatedAtUtc = now
            };

            // The account, profile and role are created together or not at all.
            await using var transaction = await db.Database.BeginTransactionAsync();

            // CreateAsync checks the password rules and stores only a salted hash.
            var result = await users.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                // The role is fixed here. It never comes from the form, so nobody can register as an admin.
                result = await users.AddToRoleAsync(user, AppRoles.Customer);
            }

            if (result.Succeeded)
            {
                await transaction.CommitAsync();
            }

            return (result, user);
        });
    }

    public Task<ProfileViewModel?> GetProfileAsync(string userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new ProfileViewModel
            {
                FirstName = u.Profile == null ? "" : u.Profile.FirstName,
                LastName = u.Profile == null ? "" : u.Profile.LastName,
                PhoneNumber = u.PhoneNumber,
                Email = u.Email
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task UpdateProfileAsync(string userId, ProfileViewModel model)
    {
        var user = await db.Users.Include(u => u.Profile).SingleAsync(u => u.Id == userId);
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        user.Profile ??= new CustomerProfile { UserId = userId, FirstName = "", LastName = "" };
        user.Profile.FirstName = model.FirstName.Trim();
        user.Profile.LastName = model.LastName.Trim();
        user.Profile.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
    }
}
