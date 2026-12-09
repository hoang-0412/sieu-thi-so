using ECommerce.Services;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

public class CartController : Controller
{
    private readonly CartService _cartService;

    public CartController(CartService cartService)
    {
        _cartService = cartService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await _cartService.GetCartViewModelAsync(this.GetUserId());
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid variantId, int quantity = 1, string? returnUrl = null)
    {
        var res = await _cartService.AddToCartAsync(this.GetUserId(), variantId, quantity);
        TempData[res.Success ? "Success" : "Error"] = res.Message;

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid cartItemId, int quantity)
    {
        var res = await _cartService.UpdateQuantityAsync(this.GetUserId(), cartItemId, quantity);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid cartItemId)
    {
        var res = await _cartService.RemoveItemAsync(this.GetUserId(), cartItemId);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Count()
    {
        var count = await _cartService.GetCartItemCountAsync(this.GetUserId());
        return Json(new { count });
    }
}
