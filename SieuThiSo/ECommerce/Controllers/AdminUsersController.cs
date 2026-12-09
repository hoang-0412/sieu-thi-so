using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AdminUsersController : Controller
{
    private readonly AuthService _authService;
    private readonly AuditService _auditService;

    public AdminUsersController(AuthService authService, AuditService auditService)
    {
        _authService = authService;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index(string? q = null, string? role = null)
    {
        var users = await _authService.SearchUsersAsync(q, role);
        ViewBag.AllRoles = await _authService.GetAllRolesAsync();
        ViewBag.Query = q;
        ViewBag.RoleFilter = role;
        return View(users);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(AdminCreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập đầy đủ thông tin tài khoản hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var res = await _authService.CreateUserByAdminAsync(this.GetUserId()!.Value, model);
        this.SetFlash(res);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleRole(Guid userId, string roleName, bool grant)
    {
        var res = await _authService.AssignRoleAsync(this.GetUserId()!.Value, userId, roleName, grant);
        this.SetFlash(res);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(Guid userId, bool isActive, bool unlockLockout = true)
    {
        var res = await _authService.SetUserActiveAndUnlockAsync(this.GetUserId()!.Value, userId, isActive, unlockLockout);
        this.SetFlash(res);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs(string? actionFilter = null)
    {
        var logs = await _auditService.GetRecentLogsAsync(actionFilter);
        ViewBag.ActionFilter = actionFilter;
        ViewBag.DistinctActions = await _auditService.GetDistinctActionsAsync();
        return View(logs);
    }
}
