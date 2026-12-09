using ECommerce.Models.Enums;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize]
public class PaymentController : Controller
{
    private readonly PaymentService _paymentService;

    public PaymentController(PaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<IActionResult> Gateway(string orderCode)
    {
        var isStaff = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Sales);
        var model = await _paymentService.GetGatewayModelAsync(orderCode, isStaff ? null : this.GetUserId());
        if (model is null)
        {
            TempData["Error"] = "Không tìm thấy đơn hàng cần thanh toán.";
            return RedirectToAction("Index", "MyOrders");
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SimulateCallback(string orderCode, PaymentMethodType paymentMethod, string idempotencyKey, bool isSuccess = true)
    {
        var result = await _paymentService.ProcessCallbackAsync(new ApiPaymentCallbackRequest
        {
            OrderCode = orderCode,
            PaymentMethod = paymentMethod,
            IdempotencyKey = idempotencyKey,
            IsSuccess = isSuccess
        }, this.GetUserId());

        if (result.IsDuplicate)
        {
            TempData["Info"] = result.Message;
        }
        else
        {
            TempData[result.Success ? "Success" : "Error"] = result.Message;
        }

        return RedirectToAction(nameof(Gateway), new { orderCode });
    }
}
