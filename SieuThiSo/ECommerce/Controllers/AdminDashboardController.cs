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

    public async Task<IActionResult> Index(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var report = await _reportService.GetDashboardReportAsync(fromDate, toDate);
        return View(report);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var bytes = await _reportService.ExportRevenueCsvAsync(fromDate, toDate);
        var fileName = $"BaoCaoDoanhThu_{DateTime.Now:yyyyMMdd_HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}
