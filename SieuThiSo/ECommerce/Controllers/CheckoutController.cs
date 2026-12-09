using ECommerce.Models.Enums;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly CartService _cartService;
    private readonly OrderService _orderService;
    private readonly VoucherService _voucherService;
    private readonly AuthService _authService;

    public CheckoutController(
        CartService cartService,
        OrderService orderService,
        VoucherService voucherService,
        AuthService authService)
    {
        _cartService = cartService;
        _orderService = orderService;
        _voucherService = voucherService;
        _authService = authService;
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

        var addresses = await _authService.GetAddressesAsync(userId);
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
            await PopulateCheckoutLookupsAsync(userId, model);
            return View("Index", model);
        }

        var result = await _orderService.PlaceOrderAsync(userId, model);
        if (!result.Success || result.Data is null)
        {
            TempData["Error"] = result.Message;
            await PopulateCheckoutLookupsAsync(userId, model);
            var quote = await _orderService.CalculateQuoteAsync(userId, model.Province, model.VoucherCode, model.PaymentMethod);
            model.EstimatedShippingFee = quote.ShippingFee;
            model.EstimatedDiscount = quote.DiscountAmount;
            model.EstimatedTotal = quote.TotalAmount;
            return View("Index", model);
        }

        var order = result.Data;
        if (model.SaveNewAddress)
        {
            await _authService.SaveAddressAsync(userId, new AddressFormViewModel
            {
                RecipientName = model.RecipientName,
                PhoneNumber = model.PhoneNumber,
                Province = model.Province,
                District = model.District,
                Ward = model.Ward,
                StreetAddress = model.StreetAddress,
                IsDefault = false
            });
        }

        TempData["Success"] = result.Message;
        return order.Status == (byte)OrderStatus.PendingPayment
            ? RedirectToAction("Gateway", "Payment", new { orderCode = order.OrderCode })
            : RedirectToAction("Detail", "MyOrders", new { orderCode = order.OrderCode });
    }

    private async Task PopulateCheckoutLookupsAsync(Guid userId, CheckoutViewModel model)
    {
        model.Cart = await _cartService.GetCartViewModelAsync(userId);
        model.SavedAddresses = await _authService.GetAddressesAsync(userId);
        model.AvailableVouchers = await _voucherService.GetActivePublicVouchersAsync();
    }
}
