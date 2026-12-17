using System.Text;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;
using Quire.Web.ViewModels;

namespace Quire.Web.Areas.Admin.Controllers;

public class ReportsController(IReportService reports) : AdminController
{
    public async Task<IActionResult> Index([FromQuery] ReportFilter filter, CancellationToken cancellationToken) =>
        View(await reports.GetSalesReportAsync(filter, cancellationToken));

    public async Task<IActionResult> Export([FromQuery] ReportFilter filter, CancellationToken cancellationToken)
    {
        var report = await reports.GetSalesReportAsync(filter, cancellationToken);

        // The byte order mark makes Excel read the file as UTF-8.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(reports.ToCsv(report))).ToArray();
        return File(bytes, "text/csv", $"quire-sales-{report.From:yyyy-MM-dd}-to-{report.To:yyyy-MM-dd}.csv");
    }
}
