using System.ComponentModel.DataAnnotations;

namespace Quire.Web.ViewModels;

public enum ProductSort
{
    Newest,
    PriceLowToHigh,
    PriceHighToLow,
    Name
}

/// <summary>The search box, filters and sort order, bound from the query string.</summary>
public class CatalogFilter
{
    [StringLength(100)]
    public string? Search { get; set; }

    [StringLength(80)]
    public string? Category { get; set; }

    [Display(Name = "Lowest price"), Range(0, 1_000_000, ErrorMessage = "Enter a price of 0 or more.")]
    public decimal? MinPrice { get; set; }

    [Display(Name = "Highest price"), Range(0, 1_000_000, ErrorMessage = "Enter a price of 0 or more.")]
    public decimal? MaxPrice { get; set; }

    public bool InStockOnly { get; set; }
    public ProductSort Sort { get; set; }
    public int Page { get; set; } = 1;
}

public record CategoryLinkViewModel(string Name, string Slug, string? Description, int ProductCount);

public class ProductCardViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required string Slug { get; init; }
    public required string CategoryName { get; init; }
    public decimal Price { get; init; }
    public int StockQuantity { get; init; }
    public int LowStockThreshold { get; init; }
    public string? ImageUrl { get; init; }
    public double? AverageRating { get; init; }
    public int ReviewCount { get; init; }
}

public record HomeViewModel(
    IReadOnlyList<ProductCardViewModel> Featured,
    IReadOnlyList<CategoryLinkViewModel> Categories);

public record CatalogViewModel(
    CatalogFilter Filter,
    PagedResult<ProductCardViewModel> Products,
    IReadOnlyList<CategoryLinkViewModel> Categories)
{
    public CategoryLinkViewModel? CurrentCategory =>
        Categories.FirstOrDefault(c => c.Slug == Filter.Category);
}

public class ProductDetailsViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required string Slug { get; init; }
    public required string Sku { get; init; }
    public required string Description { get; init; }
    public required string CategoryName { get; init; }
    public required string CategorySlug { get; init; }
    public decimal Price { get; init; }
    public int StockQuantity { get; init; }
    public int LowStockThreshold { get; init; }
    public IReadOnlyList<string> ImageUrls { get; init; } = [];
    public IReadOnlyList<ReviewViewModel> Reviews { get; set; } = [];

    public double? AverageRating => Reviews.Count == 0 ? null : Reviews.Average(r => r.Rating);

    /// <summary>Set only when the signed-in customer has received this product.</summary>
    public ReviewFormViewModel? ReviewForm { get; set; }

    public int MaxQuantity { get; set; }
}

public record ReviewViewModel(int Rating, string Title, string Comment, string Author, DateTime CreatedAtUtc);

public class ReviewFormViewModel
{
    public int ProductId { get; set; }

    [Range(1, 5, ErrorMessage = "Choose a rating from 1 to 5 stars.")]
    public int Rating { get; set; }

    [Required, StringLength(100, MinimumLength = 3)]
    [Display(Name = "Headline")]
    public string Title { get; set; } = "";

    [Required, StringLength(1000, MinimumLength = 10)]
    [Display(Name = "Your review")]
    public string Comment { get; set; } = "";

    public bool IsExisting { get; set; }
}
