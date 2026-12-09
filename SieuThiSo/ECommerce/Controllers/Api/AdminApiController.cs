using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/admin")]
[Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
public class AdminApiController : ControllerBase
{
    private readonly InventoryService _inventoryService;
    private readonly ReportService _reportService;

    public AdminApiController(InventoryService inventoryService, ReportService reportService)
    {
        _inventoryService = inventoryService;
        _reportService = reportService;
    }

    [HttpGet("inventory/low-stock")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = $"{RoleNames.Admin},{RoleNames.Warehouse}")]
    public async Task<IActionResult> GetLowStock()
    {
        var items = await _inventoryService.ListLowStockItemsAsync();
        return Ok(items);
    }

    [HttpGet("reports/revenue")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = $"{RoleNames.Admin},{RoleNames.Sales}")]
    public async Task<IActionResult> GetRevenueReport()
    {
        var report = await _reportService.GetDashboardReportAsync();
        return Ok(new
        {
            report.TotalRevenue,
            report.TodayRevenue,
            report.MonthRevenue,
            report.TotalOrders,
            report.PendingOrdersCount,
            report.LowStockCount,
            report.ActiveProductsCount,
            report.DailyRevenue,
            report.MonthlyRevenue,
            report.TopProducts,
            report.OrdersByStatus,
            report.VoucherPerformance
        });
    }
}
