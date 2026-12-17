using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;
using Quire.Web.Models;

namespace Quire.Web.Data;

/// <summary>Runs once when the application starts. Every step is safe to run again.</summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var seed = provider.GetRequiredService<IOptions<SeedOptions>>().Value;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        if (provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
        {
            logger.LogInformation("Applying database migrations");
            await db.Database.MigrateAsync();
        }

        await CreateAdminAsync(provider.GetRequiredService<UserManager<ApplicationUser>>(), seed, logger);

        if (seed.SampleCatalog && !await db.Categories.AnyAsync())
        {
            SampleCatalog.AddTo(db, DateTime.UtcNow);
            await db.SaveChangesAsync();
            logger.LogInformation("Added the sample catalogue");
        }
    }

    private static async Task CreateAdminAsync(
        UserManager<ApplicationUser> users, SeedOptions seed, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(seed.AdminEmail) || string.IsNullOrWhiteSpace(seed.AdminPassword))
        {
            logger.LogInformation("No Seed:AdminEmail and Seed:AdminPassword configured, so no admin account was created");
            return;
        }

        // An existing account is never changed, so editing the setting cannot reset a live password.
        if (await users.FindByEmailAsync(seed.AdminEmail) is not null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var admin = new ApplicationUser
        {
            UserName = seed.AdminEmail,
            Email = seed.AdminEmail,
            EmailConfirmed = true,
            CreatedAtUtc = now
        };
        admin.Profile = new CustomerProfile
        {
            UserId = admin.Id, FirstName = "Store", LastName = "Admin", UpdatedAtUtc = now
        };

        var result = await users.CreateAsync(admin, seed.AdminPassword);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(admin, AppRoles.Admin);
        }

        if (!result.Succeeded)
        {
            // The descriptions explain which password rule failed. They never contain the password.
            throw new InvalidOperationException(
                "The admin account could not be created: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Created the admin account");
    }
}
