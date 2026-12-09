using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AdminVouchersController : Controller
{
    private readonly VoucherService _voucherService;

    public AdminVouchersController(VoucherService voucherService)
    {
        _voucherService = voucherService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Form = new AdminVoucherFormViewModel();
        var vouchers = await _voucherService.GetAllAsync();
        return View(vouchers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminVoucherFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu mã giảm giá không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var res = await _voucherService.CreateVoucherAsync(this.GetUserId()!.Value, model);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id)
    {
        var res = await _voucherService.ToggleActiveAsync(this.GetUserId()!.Value, id);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
