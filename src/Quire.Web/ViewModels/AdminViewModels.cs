using System.ComponentModel.DataAnnotations;
using Quire.Web.Models;

namespace Quire.Web.ViewModels;

public record DashboardViewModel(
    int CustomerCount,
    int ProductCount,
    int OrderCount,
    decimal DeliveredSales,
    decimal OpenOrderValue,
    int PendingOrderCount,
    IReadOnlyList<OrderSummaryViewModel> RecentOrders,
    IReadOnlyList<LowStockViewModel> LowStock);

public record LowStockViewModel(int ProductId, string Name, string Sku, int StockQuantity, int LowStockThreshold);

public record ProductListItemViewModel(
    int Id, string Name, string Sku, string CategoryName, decimal Price, int StockQuantity,
    int LowStockThreshold, bool IsActive, bool IsFeatured, string? ImageUrl);

public class ProductFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(120, MinimumLength = 3)]
    public string Name { get; set; } = "";

    [Required, StringLength(30), Display(Name = "SKU")]
    [RegularExpression("^[A-Za-z0-9][A-Za-z0-9-]*$", ErrorMessage = "Use letters, numbers and hyphens only.")]
    public string Sku { get; set; } = "";

    [Required(ErrorMessage = "Choose a category."), Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Required, StringLength(2000, MinimumLength = 10)]
    public string Description { get; set; } = "";

    [Required, Range(0.01, 1_000_000, ErrorMessage = "The price must be between 0.01 and 1,000,000.")]
    public decimal? Price { get; set; }

    /// <summary>Only used when creating. Afterwards stock changes go through the Inventory page.</summary>
    [Range(0, 100_000), Display(Name = "Opening stock")]
    public int InitialStock { get; set; }

    [Range(0, 10_000), Display(Name = "Low-stock alert level")]
    public int LowStockThreshold { get; set; } = 5;

    [Display(Name = "Show in the shop")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Feature on the homepage")]
    public bool IsFeatured { get; set; }

    [Display(Name = "Add images")]
    public List<IFormFile> NewImages { get; set; } = [];

    public List<int> RemoveImageIds { get; set; } = [];
    public int? MainImageId { get; set; }
    public Guid EditToken { get; set; }

    // Display only.
    public IReadOnlyList<ProductImage> ExistingImages { get; set; } = [];
    public IReadOnlyList<Category> Categories { get; set; } = [];
}

public record CategoryListItemViewModel(int Id, string Name, string? Description, bool IsActive, int ProductCount);

public class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; set; } = "";

    [StringLength(300)]
    public string? Description { get; set; }

    [Display(Name = "Show in the shop")]
    public bool IsActive { get; set; } = true;
}

public class StockAdjustmentViewModel
{
    public int ProductId { get; set; }

    [Display(Name = "Change in units")]
    [Required, Range(-100_000, 100_000)]
    public int? QuantityChange { get; set; }

    [Required]
    public StockMovementReason Reason { get; set; } = StockMovementReason.Restock;

    [StringLength(200), Display(Name = "Note (optional)")]
    public string? Note { get; set; }
}

public record StockMovementViewModel(
    DateTime CreatedAtUtc, int QuantityChange, StockMovementReason Reason, string? Note, string? OrderNumber, string? By);

public record InventoryDetailsViewModel(
    int ProductId, string Name, string Sku, int StockQuantity, int LowStockThreshold,
    IReadOnlyList<StockMovementViewModel> Movements)
{
    public StockAdjustmentViewModel Adjustment { get; set; } = new() { ProductId = ProductId };
}

public record CustomerListItemViewModel(
    string Id, string Name, string Email, DateTime CreatedAtUtc, int OrderCount, decimal DeliveredSpend, bool IsDeactivated);

public record CustomerDetailsViewModel(
    CustomerListItemViewModel Summary,
    string? PhoneNumber,
    IReadOnlyList<Address> Addresses,
    IReadOnlyList<OrderSummaryViewModel> Orders);

public record AdminReviewViewModel(
    int Id, string ProductName, string ProductSlug, string Author, int Rating, string Title, string Comment,
    DateTime CreatedAtUtc, bool IsHidden);

public class ReportFilter
{
    [DataType(DataType.Date)]
    public DateOnly? From { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? To { get; set; }
}

public record DailySalesViewModel(DateOnly Day, int Orders, decimal Sales);
public record ProductSalesViewModel(string ProductName, string Sku, int UnitsSold, decimal Sales);
public record StatusCountViewModel(OrderStatus Status, int Orders, decimal Value);

public record SalesReportViewModel(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<DailySalesViewModel> Daily,
    IReadOnlyList<ProductSalesViewModel> Products,
    IReadOnlyList<StatusCountViewModel> Statuses)
{
    public decimal TotalSales => Daily.Sum(d => d.Sales);
    public int DeliveredOrders => Daily.Sum(d => d.Orders);
    public decimal AverageOrderValue => DeliveredOrders == 0 ? 0 : TotalSales / DeliveredOrders;
}
