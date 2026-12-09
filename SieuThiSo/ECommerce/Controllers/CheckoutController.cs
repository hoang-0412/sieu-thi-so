using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly CartService _cartService;
    private readonly OrderService _orderService;
    private readonly VoucherService _voucherService;
    private readonly EcommerceDbContext _db;

    public CheckoutController(
        CartService cartService,
        OrderService orderService,
        VoucherService voucherService,
        EcommerceDbContext db)
    {
        _cartService = cartService;
        _orderService = orderService;
        _voucherService = voucherService;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? voucherCode = null)
    {
        var userId = this.GetUserId()!.Value;
        var cart = await _cartService.GetCartViewModelAsync(userId);
        if (cart.Items.Count == 0)
        {
            TempData["Error"] = "Giỏ hàng đang trống. Vui lòng chọn sản phẩm trước khi đặt hàng.";
            return RedirectToAction("Index", "Catalog");
        }

        var addresses = await _db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .ToListAsync();

        var defaultAddr = addresses.FirstOrDefault();
        var model = new CheckoutViewModel
        {
            Cart = cart,
            SavedAddresses = addresses,
            SelectedAddressId = defaultAddr?.Id,
            RecipientName = defaultAddr?.RecipientName ?? User.Identity?.Name ?? string.Empty,
            PhoneNumber = defaultAddr?.PhoneNumber ?? string.Empty,
            Province = defaultAddr?.Province ?? "TP. Hồ Chí Minh",
            District = defaultAddr?.District ?? string.Empty,
            Ward = defaultAddr?.Ward ?? string.Empty,
            StreetAddress = defaultAddr?.StreetAddress ?? string.Empty,
            VoucherCode = voucherCode,
            AvailableVouchers = await _voucherService.GetActivePublicVouchersAsync()
        };

        var quote = await _orderService.CalculateQuoteAsync(userId, model.Province, model.VoucherCode, model.PaymentMethod);
        model.EstimatedShippingFee = quote.ShippingFee;
        model.EstimatedDiscount = quote.DiscountAmount;
        model.EstimatedTotal = quote.TotalAmount;
        model.VoucherApplied = quote.VoucherId.HasValue;
        model.VoucherMessage = quote.Message;

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Quote(string province, string? voucherCode, PaymentMethodType paymentMethod = PaymentMethodType.COD)
    {
        var userId = this.GetUserId()!.Value;
        var quote = await _orderService.CalculateQuoteAsync(userId, province, voucherCode, paymentMethod);
        return Json(quote);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
    {
        var userId = this.GetUserId()!.Value;

        if (!ModelState.IsValid)
        {
            model.Cart = await _cartService.GetCartViewModelAsync(userId);
            model.SavedAddresses = await _db.Addresses.AsNoTracking().Where(a => a.UserId == userId).ToListAsync();
            model.AvailableVouchers = await _voucherService.GetActivePublicVouchersAsync();
            return View("Index", model);
        }

        var result = await _orderService.PlaceOrderAsync(userId, model);
        if (!result.Success || result.Data is null)
        {
            TempData["Error"] = result.Message;
            model.Cart = await _cartService.GetCartViewModelAsync(userId);
            model.SavedAddresses = await _db.Addresses.AsNoTracking().Where(a => a.UserId == userId).ToListAsync();
            model.AvailableVouchers = await _voucherService.GetActivePublicVouchersAsync();
            var quote = await _orderService.CalculateQuoteAsync(userId, model.Province, model.VoucherCode, model.PaymentMethod);
            model.EstimatedShippingFee = quote.ShippingFee;
            model.EstimatedDiscount = quote.DiscountAmount;
            model.EstimatedTotal = quote.TotalAmount;
            return View("Index", model);
        }

        var order = result.Data;
        if (order.Status == (byte)OrderStatus.PendingPayment)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction("Gateway", "Payment", new { orderCode = order.OrderCode });
        }

        TempData["Success"] = result.Message;
        return RedirectToAction("Detail", "MyOrders", new { orderCode = order.OrderCode });
    }
}
