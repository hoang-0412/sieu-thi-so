using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/admin")]
[Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
public class AdminApiController : ControllerBase
{
    private readonly VoucherService _voucherService;
    private readonly AuthService _authService;
    private readonly ReportService _reportService;
    private readonly AuditService _auditService;

    public AdminApiController(
        VoucherService voucherService,
        AuthService authService,
        ReportService reportService,
        AuditService auditService)
    {
        _voucherService = voucherService;
        _authService = authService;
        _reportService = reportService;
        _auditService = auditService;
    }

    [HttpGet("vouchers")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> GetVouchers() => Ok(await _voucherService.GetAllAsync());

    [HttpPost("vouchers")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> CreateVoucher([FromBody] AdminVoucherFormViewModel model)
        => this.ToApiResponse(await _voucherService.CreateVoucherAsync(this.GetUserId()!.Value, model));

    [HttpPut("vouchers/{id:guid}")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> UpdateVoucher(Guid id, [FromBody] AdminVoucherFormViewModel model)
    {
        model.Id = id;
        return this.ToApiResponse(await _voucherService.UpdateVoucherAsync(this.GetUserId()!.Value, model));
    }

    [HttpGet("users")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> GetUsers([FromQuery] string? q = null, [FromQuery] string? role = null)
    {
        var users = await _authService.SearchUsersAsync(q, role);
        return Ok(users.Select(u => new
        {
            u.Id,
            u.Email,
            u.FullName,
            u.PhoneNumber,
            u.IsActive,
            u.IsEmailConfirmed,
            Roles = u.Roles.Select(r => r.Name)
        }));
    }

    [HttpPost("users/{userId:guid}/roles")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> AssignRole(Guid userId, [FromBody] ApiAssignRoleRequest request)
        => this.ToApiResponse(await _authService.AssignRoleAsync(this.GetUserId()!.Value, userId, request.RoleName, request.Grant));

    [HttpPut("users/{userId:guid}/status")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> SetUserStatus(Guid userId, [FromBody] ApiUserStatusRequest request)
        => this.ToApiResponse(await _authService.SetUserActiveAndUnlockAsync(this.GetUserId()!.Value, userId, request.IsActive, request.UnlockLockout));

    [HttpGet("reports/revenue")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = $"{RoleNames.Admin},{RoleNames.Sales}")]
    public async Task<IActionResult> GetRevenueReport([FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
    {
        var report = await _reportService.GetDashboardReportAsync(fromDate, toDate);
        return Ok(new
        {
            report.TotalRevenue,
            report.TodayRevenue,
            report.MonthRevenue,
            report.TotalOrders,
            report.PendingOrdersCount,
            report.LowStockCount,
            report.ActiveProductsCount,
            report.TotalSkus,
            report.TotalOnHand,
            report.TotalReserved,
            report.TotalInventoryValue,
            report.DailyRevenue,
            report.MonthlyRevenue,
            report.TopProducts,
            report.OrdersByStatus,
            report.VoucherPerformance
        });
    }

    [HttpGet("audit-logs")]
    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
    public async Task<IActionResult> GetAuditLogs([FromQuery] string? actionFilter = null)
    {
        var logs = await _auditService.GetRecentLogsAsync(actionFilter);
        return Ok(logs.Select(a => new
        {
            a.Id,
            a.Action,
            a.EntityName,
            a.EntityId,
            UserEmail = a.User != null ? a.User.Email : null,
            a.OldValues,
            a.NewValues,
            a.CreatedAt
        }));
    }
}
