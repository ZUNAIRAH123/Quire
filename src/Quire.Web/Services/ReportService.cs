using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IReportService
{
    Task<DashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<SalesReportViewModel> GetSalesReportAsync(ReportFilter filter, CancellationToken cancellationToken = default);
    string ToCsv(SalesReportViewModel report);
}

/// <summary>
/// "Sales" always means delivered orders, because with Cash on Delivery that is when money is received.
/// Orders still on their way are reported separately as open order value.
/// </summary>
public class ReportService(ApplicationDbContext db, TimeProvider clock) : IReportService
{
    private const int MaxReportDays = 366;

    public async Task<DashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var customers = await db.UserRoles
            .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role.Name)
            .CountAsync(name => name == AppRoles.Customer, cancellationToken);
        var products = await db.Products.CountAsync(cancellationToken);

        var byStatus = await db.Orders
            .GroupBy(o => o.Status)
            .Select(g => new StatusCountViewModel(g.Key, g.Count(), g.Sum(o => o.Total)))
            .ToListAsync(cancellationToken);

        var recent = await db.Orders.AsNoTracking()
            .OrderByDescending(o => o.PlacedAtUtc).ThenByDescending(o => o.Id)
            .Take(8)
            .Select(OrderService.ToSummary)
            .ToListAsync(cancellationToken);

        var lowStock = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && p.StockQuantity <= p.LowStockThreshold)
            .OrderBy(p => p.StockQuantity).ThenBy(p => p.Name)
            .Take(8)
            .Select(p => new LowStockViewModel(p.Id, p.Name, p.Sku, p.StockQuantity, p.LowStockThreshold))
            .ToListAsync(cancellationToken);

        return new DashboardViewModel(
            customers,
            products,
            byStatus.Sum(s => s.Orders),
            byStatus.Where(s => s.Status == OrderStatus.Delivered).Sum(s => s.Value),
            byStatus.Where(s => s.Status is not (OrderStatus.Delivered or OrderStatus.Cancelled)).Sum(s => s.Value),
            byStatus.Where(s => s.Status == OrderStatus.Pending).Sum(s => s.Orders),
            recent,
            lowStock);
    }

    public async Task<SalesReportViewModel> GetSalesReportAsync(ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var (from, to) = NormaliseRange(filter);
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        // Sales are dated by the day the cash was collected.
        var delivered = db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Paid && p.PaidAtUtc >= start && p.PaidAtUtc < end);

        var dailyRows = await delivered
            .GroupBy(p => p.PaidAtUtc!.Value.Date)
            .Select(g => new { Day = g.Key, Orders = g.Count(), Sales = g.Sum(p => p.Amount) })
            .ToListAsync(cancellationToken);
        var byDay = dailyRows.ToDictionary(r => DateOnly.FromDateTime(r.Day));

        // Add the days without sales, so the chart does not hide them.
        var daily = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(from.AddDays)
            .Select(day => byDay.TryGetValue(day, out var row)
                ? new DailySalesViewModel(day, row.Orders, row.Sales)
                : new DailySalesViewModel(day, 0, 0))
            .ToList();

        // Grouped by product, so renaming a product does not split its sales into two rows.
        var productRows = await db.OrderItems
            .Where(i => i.Order.Payment.Status == PaymentStatus.Paid
                        && i.Order.Payment.PaidAtUtc >= start && i.Order.Payment.PaidAtUtc < end)
            .GroupBy(i => new { i.ProductId, i.Product.Name, i.Product.Sku })
            .Select(g => new
            {
                g.Key.Name,
                g.Key.Sku,
                Units = g.Sum(i => i.Quantity),
                Sales = g.Sum(i => i.UnitPrice * i.Quantity)
            })
            .ToListAsync(cancellationToken);
        var products = productRows
            .OrderByDescending(p => p.Sales).ThenBy(p => p.Name)
            .Select(p => new ProductSalesViewModel(p.Name, p.Sku, p.Units, p.Sales))
            .ToList();

        var statusRows = await db.Orders
            .Where(o => o.PlacedAtUtc >= start && o.PlacedAtUtc < end)
            .GroupBy(o => o.Status)
            .Select(g => new StatusCountViewModel(g.Key, g.Count(), g.Sum(o => o.Total)))
            .ToListAsync(cancellationToken);
        var statuses = Enum.GetValues<OrderStatus>()
            .Select(status => statusRows.FirstOrDefault(r => r.Status == status) ?? new StatusCountViewModel(status, 0, 0))
            .ToList();

        return new SalesReportViewModel(from, to, daily, products, statuses);
    }

    public string ToCsv(SalesReportViewModel report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Product,SKU,Units sold,Sales");
        foreach (var row in report.Products)
        {
            csv.Append(Escape(row.ProductName)).Append(',')
                .Append(Escape(row.Sku)).Append(',')
                .Append(row.UnitsSold.ToString(CultureInfo.InvariantCulture)).Append(',')
                .AppendLine(row.Sales.ToString("0.00", CultureInfo.InvariantCulture));
        }

        return csv.ToString();
    }

    private (DateOnly From, DateOnly To) NormaliseRange(ReportFilter filter)
    {
        var to = filter.To ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var from = filter.From ?? to.AddDays(-29);
        if (from > to)
        {
            (from, to) = (to, from);
        }

        // A limit on the range keeps one request from asking for decades of data.
        return to.DayNumber - from.DayNumber >= MaxReportDays ? (to.AddDays(1 - MaxReportDays), to) : (from, to);
    }

    /// <summary>
    /// Quotes the value and neutralises text that Excel would run as a formula (CSV injection).
    /// </summary>
    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
