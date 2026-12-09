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
    public async Task<IActionResult> Index() =>
        View(await _cartService.GetCartViewModelAsync(this.GetUserId()));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid variantId, int quantity = 1, string? returnUrl = null)
    {
        this.SetFlash(await _cartService.AddToCartAsync(this.GetUserId(), variantId, quantity));
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid cartItemId, int quantity)
    {
        this.SetFlash(await _cartService.UpdateQuantityAsync(this.GetUserId(), cartItemId, quantity));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid cartItemId)
    {
        this.SetFlash(await _cartService.RemoveItemAsync(this.GetUserId(), cartItemId));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        this.SetFlash(await _cartService.ClearCartAsync(this.GetUserId()));
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Count() =>
        Json(new { count = await _cartService.GetCartItemCountAsync(this.GetUserId()) });
}
