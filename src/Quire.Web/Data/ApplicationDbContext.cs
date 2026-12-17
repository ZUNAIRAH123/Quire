using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Quire.Web.Models;

namespace Quire.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // All money is decimal(18,2). Never use double or float for money: they cannot hold 0.10 exactly.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

        // SQL Server does not remember that a datetime2 is UTC, so mark it as UTC when reading.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

        // Store enums as readable text ("Shipped") instead of a number that means nothing in SSMS.
        configurationBuilder.Properties<OrderStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<PaymentMethod>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<PaymentStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StockMovementReason>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Picks up every IEntityTypeConfiguration<T> class in the Configurations/Entities folder.
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // The two roles are part of the schema, so they are created by the migration itself.
        builder.Entity<IdentityRole>().HasData(
            new IdentityRole
            {
                Id = "8a0c1a5e-6d5b-4b7e-9a55-0b6a3c1f1a01",
                Name = AppRoles.Admin,
                NormalizedName = AppRoles.Admin.ToUpperInvariant(),
                ConcurrencyStamp = "8a0c1a5e-6d5b-4b7e-9a55-0b6a3c1f1a01"
            },
            new IdentityRole
            {
                Id = "8a0c1a5e-6d5b-4b7e-9a55-0b6a3c1f1a02",
                Name = AppRoles.Customer,
                NormalizedName = AppRoles.Customer.ToUpperInvariant(),
                ConcurrencyStamp = "8a0c1a5e-6d5b-4b7e-9a55-0b6a3c1f1a02"
            });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
