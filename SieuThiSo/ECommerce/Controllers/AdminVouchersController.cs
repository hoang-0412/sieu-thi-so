using ECommerce.Models.Enums;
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
        return View(await _voucherService.GetAllAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var detail = await _voucherService.GetByIdWithUsagesAsync(id);
        if (detail is null)
        {
            TempData["Error"] = "Không tìm thấy mã giảm giá.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.Detail = detail;
        var v = detail.Voucher;
        return View(new AdminVoucherFormViewModel
        {
            Id = v.Id,
            Code = v.Code,
            DiscountType = (VoucherDiscountType)v.DiscountType,
            DiscountValue = v.DiscountValue,
            MaxDiscountAmount = v.MaxDiscountAmount,
            MinOrderValue = v.MinOrderValue,
            StartDate = v.StartDate.ToLocalTime().Date,
            EndDate = v.EndDate.ToLocalTime().Date,
            MaxTotalUses = v.MaxTotalUses,
            MaxUsesPerUser = v.MaxUsesPerUser,
            IsActive = v.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdminVoucherFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Thông tin mã giảm giá chưa hợp lệ.";
            return RedirectToAction(nameof(Edit), new { id = model.Id });
        }

        this.SetFlash(await _voucherService.UpdateVoucherAsync(this.GetUserId()!.Value, model));
        return RedirectToAction(nameof(Edit), new { id = model.Id });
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

        this.SetFlash(await _voucherService.CreateVoucherAsync(this.GetUserId()!.Value, model));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id)
    {
        this.SetFlash(await _voucherService.ToggleActiveAsync(this.GetUserId()!.Value, id));
        return RedirectToAction(nameof(Index));
    }
}
