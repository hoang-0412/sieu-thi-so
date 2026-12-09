using ECommerce.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize]
public class MyOrdersController : Controller
{
    private readonly OrderService _orderService;
    private readonly CartService _cartService;

    public MyOrdersController(OrderService orderService, CartService cartService)
    {
        _orderService = orderService;
        _cartService = cartService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(byte? status = null, string? q = null)
    {
        ViewBag.StatusFilter = status;
        ViewBag.Query = q;
        var orders = await _orderService.GetUserOrdersAsync(this.GetUserId()!.Value, status, q);
        return View(orders);
    }

    [HttpGet("/MyOrders/Detail/{orderCode}")]
    public async Task<IActionResult> Detail(string orderCode)
    {
        var detail = await _orderService.GetOrderDetailAsync(orderCode, this.GetUserId());
        if (detail is null)
        {
            TempData["Error"] = "Không tìm thấy đơn hàng.";
            return RedirectToAction(nameof(Index));
        }
        return View(detail);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string orderCode, string reason)
    {
        this.SetFlash(await _orderService.CancelOrderAsync(this.GetUserId()!.Value, orderCode, reason, isStaff: false));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestReturn(string orderCode, string reason, bool isIntact)
    {
        this.SetFlash(await _orderService.RequestReturnAsync(this.GetUserId()!.Value, orderCode, reason, isIntact));
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder(string orderCode)
    {
        var res = await _orderService.ReorderAsync(this.GetUserId()!.Value, orderCode, _cartService);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return res.Success ? RedirectToAction("Index", "Cart") : RedirectToAction(nameof(Detail), new { orderCode });
    }
}
