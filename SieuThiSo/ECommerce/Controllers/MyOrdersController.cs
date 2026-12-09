using ECommerce.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize]
public class MyOrdersController : Controller
{
    private readonly OrderService _orderService;

    public MyOrdersController(OrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var orders = await _orderService.GetUserOrdersAsync(this.GetUserId()!.Value);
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
        var res = await _orderService.CancelOrderAsync(this.GetUserId()!.Value, orderCode, reason, isStaff: false);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Detail), new { orderCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestReturn(string orderCode, string reason, bool isIntact)
    {
        var res = await _orderService.RequestReturnAsync(this.GetUserId()!.Value, orderCode, reason, isIntact);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Detail), new { orderCode });
    }
}
