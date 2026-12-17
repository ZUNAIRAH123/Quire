using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quire.Web.Data;
using Quire.Web.Models;

namespace Quire.Tests.Infrastructure;

/// <summary>
/// Starts the real application for a test class, with its own empty database.
/// SQLite is used by default so tests need no setup. Set the environment variable QUIRE_TEST_SQLSERVER
/// to a server connection string and the same tests run on SQL Server through the real migrations.
/// The CI pipeline does both.
/// </summary>
public class StoreFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.com";
    public const string Password = "correct-horse-7";

    private readonly string _id = Guid.NewGuid().ToString("N");
    private readonly string? _sqlServer = Environment.GetEnvironmentVariable("QUIRE_TEST_SQLSERVER");
    private int _counter;

    private string WorkFolder => Path.Combine(Path.GetTempPath(), "quire-tests", _id);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(WorkFolder);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "unused");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
        builder.UseSetting("Uploads:Path", Path.Combine(WorkFolder, "uploads"));
        builder.UseSetting("Security:AuthAttemptsPerMinute", "1000");
        builder.UseSetting("Logging:LogLevel:Default", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");

        builder.ConfigureServices(services =>
        {
            // Replace the database registration and leave everything else exactly as in production.
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(UseTestDatabase);

            var options = new DbContextOptionsBuilder<ApplicationDbContext>();
            UseTestDatabase(options);
            using var db = new ApplicationDbContext(options.Options);
            if (_sqlServer is null)
            {
                db.Database.EnsureCreated();
            }
            else
            {
                db.Database.Migrate();
            }
        });
    }

    private void UseTestDatabase(DbContextOptionsBuilder options)
    {
        if (_sqlServer is null)
        {
            options.UseSqlite($"Data Source={Path.Combine(WorkFolder, "store.db")};Foreign Keys=True");
        }
        else
        {
            options.UseSqlServer($"{_sqlServer};Database=QuireTest_{_id}", sql => sql.EnableRetryOnFailure());
        }
    }

    /// <summary>Runs code against the database or a service, the way a request would.</summary>
    public async Task<T> WithServicesAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    public Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> work) =>
        WithServicesAsync(services => work(services.GetRequiredService<ApplicationDbContext>()));

    public TestBrowser OpenBrowser() => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    }));

    public async Task<TestBrowser> SignInAsAdminAsync()
    {
        var browser = OpenBrowser();
        await browser.SignInAsync(AdminEmail, Password);
        return browser;
    }

    /// <summary>Registers a new customer through the real form and returns their signed-in browser.</summary>
    public async Task<TestBrowser> RegisterCustomerAsync(string? email = null)
    {
        var browser = OpenBrowser();
        email ??= $"customer{Interlocked.Increment(ref _counter)}-{_id[..6]}@example.com";
        var response = await browser.PostAsync("/account/register", "/account/register", new()
        {
            ["FirstName"] = "Sam",
            ["LastName"] = "Reader",
            ["Email"] = email,
            ["Password"] = Password,
            ["ConfirmPassword"] = Password
        });
        Assert.True(response.Headers.Location is not null, await response.Content.ReadAsStringAsync());
        browser.Email = email;
        return browser;
    }

    public Task<Product> AddProductAsync(string? name = null, decimal price = 10m, int stock = 10, string category = "Notebooks") =>
        WithDbAsync(async db =>
        {
            var number = Interlocked.Increment(ref _counter);
            var owner = await db.Categories.FirstOrDefaultAsync(c => c.Name == category)
                ?? new Category { Name = category, Slug = category.ToLowerInvariant() };
            var product = new Product
            {
                Name = name ?? $"Test notebook {number}",
                Slug = $"test-{number}",
                Sku = $"T-{number}",
                Description = "A notebook used by the automated tests.",
                Price = price,
                StockQuantity = stock,
                LowStockThreshold = 2,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            owner.Products.Add(product);
            db.Update(owner);
            db.Entry(product).State = EntityState.Added;
            if (owner.Id == 0)
            {
                db.Entry(owner).State = EntityState.Added;
            }

            await db.SaveChangesAsync();
            return product;
        });

    public Task<int> StockOfAsync(int productId) =>
        WithDbAsync(db => db.Products.Where(p => p.Id == productId).Select(p => p.StockQuantity).SingleAsync());

    public override async ValueTask DisposeAsync()
    {
        if (_sqlServer is not null)
        {
            await WithDbAsync(db => db.Database.EnsureDeletedAsync());
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
