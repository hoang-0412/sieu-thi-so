using ECommerce.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "StaffOnly")]
public class AdminDashboardController : Controller
{
    private readonly ReportService _reportService;

    public AdminDashboardController(ReportService reportService)
    {
        _reportService = reportService;
    }

    public async Task<IActionResult> Index()
    {
        var report = await _reportService.GetDashboardReportAsync();
        return View(report);
    }
}
