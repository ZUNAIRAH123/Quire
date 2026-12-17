using Microsoft.AspNetCore.Mvc;
using Quire.Web.Services;

namespace Quire.Web.Areas.Admin.Controllers;

public class DashboardController(IReportService reports) : AdminController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await reports.GetDashboardAsync(cancellationToken));
}
