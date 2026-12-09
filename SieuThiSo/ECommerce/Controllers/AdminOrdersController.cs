using ECommerce.Models.Enums;
using ECommerce.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "SalesOrAdmin")]
public class AdminOrdersController : Controller
{
    private readonly OrderService _orderService;
    private readonly PaymentService _paymentService;

    public AdminOrdersController(OrderService orderService, PaymentService paymentService)
    {
        _orderService = orderService;
        _paymentService = paymentService;
    }

    public async Task<IActionResult> Index(byte? status = null, string? q = null)
    {
        ViewBag.StatusFilter = status;
        ViewBag.Query = q;
        var orders = await _orderService.GetAllOrdersForStaffAsync(status, q);
        return View(orders);
    }

    [HttpGet("/AdminOrders/Detail/{orderCode}")]
    public async Task<IActionResult> Detail(string orderCode)
    {
        var detail = await _orderService.GetOrderDetailAsync(orderCode, restrictToUserId: null);
        if (detail is null)
        {
            TempData["Error"] = "Không tìm thấy đơn hàng.";
            return RedirectToAction(nameof(Index));
        }
        return View(detail);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(string orderCode, PaymentMethodType paymentMethod, string? transactionCode)
    {
        var res = await _paymentService.ProcessCallbackAsync(new ViewModels.ApiPaymentCallbackRequest
        {
            OrderCode = orderCode,
            PaymentMethod = paymentMethod,
            IdempotencyKey = $"STAFF-{orderCode}-{DateTime.UtcNow.Ticks}",
            IsSuccess = true,
            TransactionCode = transactionCode
        }, this.GetUserId());

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string orderCode, bool callConfirmed = false, string? reason = null)
    {
        this.SetFlash(await _orderService.ConfirmOrderAsync(this.GetUserId()!.Value, orderCode, callConfirmed, reason));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pack(string orderCode)
    {
        this.SetFlash(await _orderService.PackOrderAsync(this.GetUserId()!.Value, orderCode));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HandOver(string orderCode, string carrierName, string trackingNumber)
    {
        this.SetFlash(await _orderService.HandOverToCarrierAsync(this.GetUserId()!.Value, orderCode, carrierName, trackingNumber));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTracking(string orderCode, string carrierName, string trackingNumber)
    {
        this.SetFlash(await _orderService.UpdateShipmentTrackingAsync(this.GetUserId()!.Value, orderCode, carrierName, trackingNumber));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkDelivered(string orderCode)
    {
        this.SetFlash(await _orderService.MarkDeliveredAsync(this.GetUserId()!.Value, orderCode));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkFailed(string orderCode, string reason)
    {
        this.SetFlash(await _orderService.MarkDeliveryFailedAsync(this.GetUserId()!.Value, orderCode, reason));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string orderCode, string reason)
    {
        this.SetFlash(await _orderService.CancelOrderAsync(this.GetUserId()!.Value, orderCode, reason, isStaff: true));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessReturn(string orderCode, bool approve, string reason)
    {
        this.SetFlash(await _orderService.ProcessReturnAsync(this.GetUserId()!.Value, orderCode, approve, reason));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunExpiredCleanup()
    {
        var count = await _orderService.CancelExpiredOnlineOrdersAsync();
        TempData["Info"] = $"Đã quét và hủy tự động {count} đơn thanh toán online quá hạn 30 phút.";
        return RedirectToAction(nameof(Index));
    }
}
