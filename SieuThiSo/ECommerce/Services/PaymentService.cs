using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class PaymentService
{
    private readonly EcommerceDbContext _db;
    private readonly AuditService _auditService;

    public PaymentService(EcommerceDbContext db, AuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    public async Task<PaymentGatewayViewModel?> GetGatewayModelAsync(string orderCode, Guid? restrictToUserId = null)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Payments)
            .Include(o => o.StockReservations)
            .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

        if (order is null) return null;
        if (restrictToUserId.HasValue && order.UserId != restrictToUserId.Value) return null;

        return new PaymentGatewayViewModel
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            PaymentMethod = (PaymentMethodType)order.PaymentMethod,
            TotalAmount = order.TotalAmount,
            OrderStatus = order.Status,
            CreatedAt = order.CreatedAt,
            ExpiresAt = order.StockReservations
                .Where(r => r.Status == (byte)ReservationStatus.Active)
                .Select(r => (DateTime?)r.ExpiresAt)
                .FirstOrDefault(),
            DefaultIdempotencyKey = $"PAY-{order.OrderCode}-TX1",
            Payments = order.Payments.OrderByDescending(p => p.CreatedAt).ToList()
        };
    }

    /// <summary>
    /// Section 8: Idempotent payment callback. Calling repeatedly with the same IdempotencyKey
    /// returns the original result without creating duplicate payments or double-updating the order.
    /// </summary>
    public async Task<PaymentCallbackResult> ProcessCallbackAsync(ApiPaymentCallbackRequest request, Guid? actorUserId = null)
    {
        var idempKey = request.IdempotencyKey.Trim();
        var existingByKey = await _db.Payments
            .AsNoTracking()
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == idempKey);

        if (existingByKey is not null)
        {
            return new PaymentCallbackResult
            {
                Success = true,
                IsDuplicate = true,
                Message = "Giao dịch thanh toán đã được ghi nhận trước đó.",
                OrderCode = existingByKey.Order.OrderCode,
                OrderStatus = existingByKey.Order.Status,
                PaymentStatus = existingByKey.Status,
                TransactionCode = existingByKey.TransactionCode
            };
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        var order = await _db.Orders
            .Include(o => o.Payments)
            .Include(o => o.StockReservations)
            .FirstOrDefaultAsync(o => o.OrderCode == request.OrderCode.Trim());

        if (order is null)
        {
            return new PaymentCallbackResult { Success = false, Message = "Không tìm thấy đơn hàng." };
        }

        if (order.Status == (byte)OrderStatus.Cancelled)
        {
            return new PaymentCallbackResult
            {
                Success = false,
                Message = "Đơn hàng đã bị hủy (quá hạn 30 phút hoặc đã hủy trước đó).",
                OrderCode = order.OrderCode,
                OrderStatus = order.Status
            };
        }

        var now = DateTime.UtcNow;
        var txCode = string.IsNullOrWhiteSpace(request.TransactionCode)
            ? $"{request.PaymentMethod.ToString().ToUpperInvariant()}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}"
            : request.TransactionCode.Trim();

        var newPaymentStatus = request.IsSuccess ? (byte)PaymentStatus.Paid : (byte)PaymentStatus.Failed;

        // If already paid by another key, still record or refuse duplicate charge safely
        if (request.IsSuccess && order.Payments.Any(p => p.Status == (byte)PaymentStatus.Paid))
        {
            var paid = order.Payments.First(p => p.Status == (byte)PaymentStatus.Paid);
            return new PaymentCallbackResult
            {
                Success = true,
                IsDuplicate = true,
                Message = "Đơn hàng đã được thanh toán trước đó.",
                OrderCode = order.OrderCode,
                OrderStatus = order.Status,
                PaymentStatus = paid.Status,
                TransactionCode = paid.TransactionCode
            };
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            PaymentMethod = (byte)request.PaymentMethod,
            Amount = request.Amount ?? order.TotalAmount,
            Status = newPaymentStatus,
            TransactionCode = txCode,
            IdempotencyKey = idempKey,
            PaidAt = request.IsSuccess ? now : null,
            CreatedAt = now
        };
        _db.Payments.Add(payment);

        if (request.IsSuccess && order.Status == (byte)OrderStatus.PendingPayment)
        {
            var oldStatus = order.Status;
            order.Status = (byte)OrderStatus.PendingConfirmation;
            order.UpdatedAt = now;

            // Extend active stock reservations so background cleanup won't expire paid orders
            foreach (var r in order.StockReservations.Where(r => r.Status == (byte)ReservationStatus.Active))
            {
                r.ExpiresAt = now.AddDays(7);
            }

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                FromStatus = oldStatus,
                ToStatus = order.Status,
                ChangedByUserId = actorUserId ?? order.UserId,
                Reason = $"Thanh toán thành công qua {request.PaymentMethod} (Mã GD: {txCode})",
                ChangedAt = now
            });
        }

        _auditService.AddLog(actorUserId ?? order.UserId, "PaymentCallback", "Payment", payment.Id.ToString(),
            null, new { order.OrderCode, idempKey, txCode, request.IsSuccess });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return new PaymentCallbackResult
        {
            Success = request.IsSuccess,
            IsDuplicate = false,
            Message = request.IsSuccess
                ? $"Thanh toán thành công! Mã giao dịch: {txCode}"
                : "Thanh toán thất bại. Đơn hàng vẫn đang chờ thanh toán.",
            OrderCode = order.OrderCode,
            OrderStatus = order.Status,
            PaymentStatus = payment.Status,
            TransactionCode = txCode
        };
    }
}
