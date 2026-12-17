using System.Globalization;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Quire.Web.Models;

namespace Quire.Web.TagHelpers;

/// <summary>
/// &lt;local-time value="order.PlacedAtUtc" /&gt; writes the UTC time, and site.js then shows it in the
/// visitor's own time zone.
/// </summary>
public class LocalTimeTagHelper : TagHelper
{
    public DateTime Value { get; set; }
    public bool DateOnly { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "time";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("datetime", Value.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        output.Attributes.SetAttribute("data-local-time", DateOnly ? "date" : "datetime");
        output.Content.SetContent(DateOnly
            ? Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
            : Value.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + " UTC");
    }
}

/// <summary>&lt;order-status value="@order.Status" /&gt; shows a coloured label.</summary>
public class OrderStatusTagHelper : TagHelper
{
    public OrderStatus Value { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"status status-{Value.ToString().ToLowerInvariant()}");
        output.Content.SetContent(Value.ToString());
    }
}

/// <summary>&lt;star-rating value="4.5" /&gt; shows stars with a text alternative for screen readers.</summary>
public class StarRatingTagHelper : TagHelper
{
    public double Value { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "stars");
        output.Attributes.SetAttribute("role", "img");
        output.Attributes.SetAttribute(
            "aria-label", $"{Value.ToString("0.#", CultureInfo.InvariantCulture)} out of 5 stars");

        for (var star = 1; star <= 5; star++)
        {
            var icon = Value >= star - 0.25 ? "bi-star-fill" : Value >= star - 0.75 ? "bi-star-half" : "bi-star";
            output.Content.AppendHtml($"<i class=\"bi {icon}\"></i>");
        }
    }
}
