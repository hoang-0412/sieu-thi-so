using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api")]
public class OrdersApiController : ControllerBase
{
    private readonly OrderService _orderService;
    private readonly PaymentService _paymentService;

    public OrdersApiController(OrderService orderService, PaymentService paymentService)
    {
        _orderService = orderService;
        _paymentService = paymentService;
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpGet("orders")]
    public async Task<IActionResult> GetMyOrders()
    {
        var userId = this.GetUserId()!.Value;
        var orders = await _orderService.GetUserOrdersAsync(userId);
        return Ok(orders);
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpGet("orders/{orderCode}")]
    public async Task<IActionResult> GetOrder(string orderCode)
    {
        var userId = this.GetUserId()!.Value;
        var isStaff = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Sales);
        var detail = await _orderService.GetOrderDetailAsync(orderCode, isStaff ? null : userId);
        if (detail is null) return NotFound(new { message = "Không tìm thấy đơn hàng." });

        return Ok(new
        {
            detail.Order.OrderCode,
            detail.Order.Status,
            StatusName = ((OrderStatus)detail.Order.Status).ToVietnamese(),
            detail.Order.PaymentMethod,
            detail.Order.RequiresCallConfirm,
            detail.Order.SubTotal,
            detail.Order.ShippingFee,
            detail.Order.DiscountAmount,
            detail.Order.TotalAmount,
            detail.Order.CreatedAt,
            Items = detail.Order.OrderItems.Select(i => new { i.Sku, i.ProductName, i.VariantInfo, i.UnitPrice, i.Quantity }),
            Payments = detail.Order.Payments.Select(p => new { p.TransactionCode, p.IdempotencyKey, p.Status, p.Amount, p.PaidAt })
        });
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("orders")]
    public async Task<IActionResult> PlaceOrder([FromBody] ApiPlaceOrderRequest request)
    {
        var userId = this.GetUserId()!.Value;
        var model = new CheckoutViewModel
        {
            RecipientName = request.RecipientName,
            PhoneNumber = request.PhoneNumber,
            Province = request.Province,
            District = request.District,
            Ward = request.Ward,
            StreetAddress = request.StreetAddress,
            Note = request.Note,
            VoucherCode = request.VoucherCode,
            PaymentMethod = request.PaymentMethod
        };

        var res = await _orderService.PlaceOrderAsync(userId, model, request.Items.Count > 0 ? request.Items : null);
        if (!res.Success || res.Data is null)
            return BadRequest(new { message = res.Message });

        return Ok(new
        {
            res.Message,
            res.Data.OrderCode,
            res.Data.Status,
            res.Data.TotalAmount,
            res.Data.RequiresCallConfirm
        });
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("orders/{orderCode}/cancel")]
    public async Task<IActionResult> CancelOrder(string orderCode, [FromBody] string? reason = null)
    {
        var userId = this.GetUserId()!.Value;
        var isStaff = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Sales);
        var res = await _orderService.CancelOrderAsync(userId, orderCode, reason ?? "Hủy qua API", isStaff);
        if (!res.Success) return BadRequest(new { message = res.Message });
        return Ok(new { message = res.Message });
    }

    [HttpPost("payments/callback")]
    public async Task<IActionResult> PaymentCallback([FromBody] ApiPaymentCallbackRequest request)
    {
        var result = await _paymentService.ProcessCallbackAsync(request, this.GetUserId());
        if (!result.Success && !result.IsDuplicate)
            return BadRequest(result);
        return Ok(result);
    }
}
