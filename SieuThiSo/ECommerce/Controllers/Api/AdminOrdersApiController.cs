using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/admin/orders")]
[Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = $"{RoleNames.Admin},{RoleNames.Sales}")]
public class AdminOrdersApiController : ControllerBase
{
    private readonly OrderService _orderService;
    private readonly PaymentService _paymentService;

    public AdminOrdersApiController(OrderService orderService, PaymentService paymentService)
    {
        _orderService = orderService;
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<IActionResult> GetOrders([FromQuery] byte? status = null, [FromQuery] string? q = null)
    {
        var orders = await _orderService.GetAllOrdersForStaffAsync(status, q);
        return Ok(orders);
    }

    [HttpPost("{orderCode}/confirm-payment")]
    public async Task<IActionResult> ConfirmOrderPayment(string orderCode, [FromBody] ApiConfirmPaymentRequest? request)
    {
        var detail = await _orderService.GetOrderDetailAsync(orderCode);
        if (detail is null) return NotFound(new { message = "Không tìm thấy đơn hàng." });

        var res = await _paymentService.ProcessCallbackAsync(new ApiPaymentCallbackRequest
        {
            OrderCode = orderCode,
            PaymentMethod = (PaymentMethodType)detail.Order.PaymentMethod,
            IdempotencyKey = $"STAFF-{orderCode}-{DateTime.UtcNow.Ticks}",
            IsSuccess = true,
            TransactionCode = request?.TransactionCode
        }, this.GetUserId());

        return res.Success ? Ok(res) : BadRequest(res);
    }

    [HttpPost("{orderCode}/confirm")]
    public async Task<IActionResult> ConfirmOrder(string orderCode, [FromBody] ApiConfirmOrderRequest request)
        => this.ToApiResponse(await _orderService.ConfirmOrderAsync(this.GetUserId()!.Value, orderCode, request.CallConfirmed, request.Reason));

    [HttpPost("{orderCode}/pack")]
    public async Task<IActionResult> PackOrder(string orderCode)
        => this.ToApiResponse(await _orderService.PackOrderAsync(this.GetUserId()!.Value, orderCode));

    [HttpPost("{orderCode}/handover")]
    public async Task<IActionResult> HandOverOrder(string orderCode, [FromBody] ApiHandOverRequest request)
        => this.ToApiResponse(await _orderService.HandOverToCarrierAsync(this.GetUserId()!.Value, orderCode, request.CarrierName, request.TrackingNumber));

    [HttpPost("{orderCode}/deliver")]
    public async Task<IActionResult> MarkDelivered(string orderCode)
        => this.ToApiResponse(await _orderService.MarkDeliveredAsync(this.GetUserId()!.Value, orderCode));

    [HttpPost("{orderCode}/delivery-failed")]
    public async Task<IActionResult> MarkDeliveryFailed(string orderCode, [FromBody] ApiReasonRequest request)
        => this.ToApiResponse(await _orderService.MarkDeliveryFailedAsync(this.GetUserId()!.Value, orderCode, request.Reason ?? "Giao thất bại"));

    [HttpPost("{orderCode}/process-return")]
    public async Task<IActionResult> ProcessReturn(string orderCode, [FromBody] ApiProcessReturnRequest request)
        => this.ToApiResponse(await _orderService.ProcessReturnAsync(this.GetUserId()!.Value, orderCode, request.Approve, request.Reason));
}
