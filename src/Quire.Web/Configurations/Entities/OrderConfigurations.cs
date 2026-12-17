using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quire.Web.Models;

namespace Quire.Web.Configurations.Entities;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Orders_Subtotal", "[Subtotal] >= 0");
            t.HasCheckConstraint("CK_Orders_Total", "[Total] = [Subtotal] + [DeliveryFee]");
        });

        builder.Property(o => o.OrderNumber).HasMaxLength(20);
        builder.Property(o => o.CustomerNote).HasMaxLength(300);
        builder.HasIndex(o => o.OrderNumber).IsUnique();
        builder.HasIndex(o => new { o.UserId, o.PlacedAtUtc });
        builder.HasIndex(o => new { o.Status, o.PlacedAtUtc });

        // Restrict: an account with orders cannot be deleted, so sales history is never lost.
        builder.HasOne(o => o.User)
            .WithMany(u => u.Orders)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // An "owned" type: its properties become columns of the Orders table.
        builder.OwnsOne(o => o.DeliveryAddress, address =>
        {
            address.Property(a => a.RecipientName).HasMaxLength(120);
            address.Property(a => a.PhoneNumber).HasMaxLength(20);
            address.Property(a => a.Line1).HasMaxLength(150);
            address.Property(a => a.Line2).HasMaxLength(150);
            address.Property(a => a.City).HasMaxLength(80);
            address.Property(a => a.Region).HasMaxLength(80);
            address.Property(a => a.PostalCode).HasMaxLength(12);
            address.Property(a => a.Country).HasMaxLength(60);
        });
        builder.Navigation(o => o.DeliveryAddress).IsRequired();
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0");
            t.HasCheckConstraint("CK_OrderItems_UnitPrice", "[UnitPrice] > 0");
        });

        builder.Property(i => i.ProductName).HasMaxLength(120);
        builder.Property(i => i.Sku).HasMaxLength(30);

        builder.HasOne(i => i.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: a product that has been sold can be archived but not deleted.
        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.Property(h => h.Note).HasMaxLength(200);

        builder.HasOne(h => h.Order)
            .WithMany(o => o.History)
            .HasForeignKey(h => h.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(h => h.ChangedByUser)
            .WithMany()
            .HasForeignKey(h => h.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount", "[Amount] >= 0"));
        builder.HasOne(p => p.Order)
            .WithOne(o => o.Payment)
            .HasForeignKey<Payment>(p => p.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
