using ECommerce.Configuration;
using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ECommerce.Services;

public class OrderService
{
    private readonly EcommerceDbContext _db;
    private readonly ShippingCalculator _shippingCalculator;
    private readonly VoucherService _voucherService;
    private readonly CatalogService _catalogService;
    private readonly AuditService _auditService;
    private readonly StoreSettings _settings;

    public OrderService(
        EcommerceDbContext db,
        ShippingCalculator shippingCalculator,
        VoucherService voucherService,
        CatalogService catalogService,
        AuditService auditService,
        IOptions<StoreSettings> settings)
    {
        _db = db;
        _shippingCalculator = shippingCalculator;
        _voucherService = voucherService;
        _catalogService = catalogService;
        _auditService = auditService;
        _settings = settings.Value;
    }

    public async Task<CheckoutQuoteResult> CalculateQuoteAsync(
        Guid userId, string province, string? voucherCode, PaymentMethodType paymentMethod, List<ApiOrderItemInput>? explicitItems = null)
    {
        List<(decimal Price, int Weight, int Qty)> lines = [];

        if (explicitItems is not null)
        {
            var ids = explicitItems.Select(i => i.VariantId).Distinct().ToList();
            var variants = await _db.ProductVariants
                .Include(v => v.Product)
                .Where(v => ids.Contains(v.Id) && v.IsActive && v.Product.Status == (byte)ProductStatus.Active)
                .ToDictionaryAsync(v => v.Id);

            foreach (var item in explicitItems)
            {
                if (!variants.TryGetValue(item.VariantId, out var v))
                    return new CheckoutQuoteResult { Success = false, Message = "Có sản phẩm không hợp lệ hoặc đã ngừng bán." };
                lines.Add((v.Price, v.WeightGram, item.Quantity));
            }
        }
        else
        {
            var cartItems = await _db.CartItems
                .Include(ci => ci.Variant).ThenInclude(v => v.Product)
                .Where(ci => ci.Cart.UserId == userId)
                .ToListAsync();

            if (cartItems.Count == 0)
                return new CheckoutQuoteResult { Success = false, Message = "Giỏ hàng đang trống." };

            foreach (var ci in cartItems)
            {
                if (!ci.Variant.IsActive || ci.Variant.Product.Status != (byte)ProductStatus.Active)
                    return new CheckoutQuoteResult { Success = false, Message = $"Sản phẩm {ci.Variant.Product.Name} đã ngừng bán." };
                lines.Add((ci.Variant.Price, ci.Variant.WeightGram, ci.Quantity));
            }
        }

        var subTotal = lines.Sum(l => l.Price * l.Qty);
        var totalWeight = lines.Sum(l => l.Weight * l.Qty);
        var (region, shippingFee) = _shippingCalculator.Calculate(province, totalWeight);

        decimal discount = 0m;
        Guid? voucherId = null;
        string? message = null;

        if (!string.IsNullOrWhiteSpace(voucherCode))
        {
            var vr = await _voucherService.ValidateAndComputeAsync(voucherCode, userId, subTotal, shippingFee);
            if (!vr.Success)
            {
                return new CheckoutQuoteResult
                {
                    Success = false,
                    Message = vr.Message,
                    SubTotal = subTotal,
                    TotalWeightGram = totalWeight,
                    ShippingRegion = region,
                    ShippingFee = shippingFee,
                    TotalAmount = subTotal + shippingFee
                };
            }
            voucherId = vr.Data.Voucher.Id;
            discount = vr.Data.DiscountAmount;
            message = vr.Message;
        }

        var total = Math.Max(0m, subTotal + shippingFee - discount);
        return new CheckoutQuoteResult
        {
            Success = true,
            Message = message,
            SubTotal = subTotal,
            TotalWeightGram = totalWeight,
            ShippingRegion = region,
            ShippingFee = shippingFee,
            DiscountAmount = discount,
            TotalAmount = total,
            RequiresCallConfirm = paymentMethod == PaymentMethodType.COD && total > _settings.CodCallConfirmThreshold,
            VoucherId = voucherId
        };
    }

    public async Task<ServiceResult<Order>> PlaceOrderAsync(
        Guid userId,
        CheckoutViewModel model,
        List<ApiOrderItemInput>? explicitItems = null)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                return await PlaceOrderInternalAsync(userId, model, explicitItems);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                foreach (var entry in _db.ChangeTracker.Entries().ToList())
                    entry.State = EntityState.Detached;
            }
        }

        return ServiceResult<Order>.Fail("Hệ thống đang bận xử lý tồn kho đồng thời. Vui lòng thử đặt hàng lại.");
    }

    private async Task<ServiceResult<Order>> PlaceOrderInternalAsync(
        Guid userId, CheckoutViewModel model, List<ApiOrderItemInput>? explicitItems)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        List<(ProductVariant Variant, int Quantity)> requestedLines = [];
        Cart? userCart = null;

        if (explicitItems is not null && explicitItems.Count > 0)
        {
            var grouped = explicitItems
                .Where(x => x.Quantity > 0)
                .GroupBy(x => x.VariantId)
                .Select(g => (VariantId: g.Key, Qty: g.Sum(x => x.Quantity)))
                .ToList();

            if (grouped.Count == 0)
                return ServiceResult<Order>.Fail("Danh sách sản phẩm đặt hàng trống.");

            var ids = grouped.Select(g => g.VariantId).ToList();
            var variants = await _db.ProductVariants
                .Include(v => v.Product)
                .Include(v => v.InventoryItem)
                .Where(v => ids.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id);

            foreach (var g in grouped)
            {
                if (!variants.TryGetValue(g.VariantId, out var variant))
                    return ServiceResult<Order>.Fail("Không tìm thấy biến thể sản phẩm.");
                requestedLines.Add((variant, g.Qty));
            }
        }
        else
        {
            userCart = await _db.Carts
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.Variant)
                        .ThenInclude(v => v.Product)
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.Variant)
                        .ThenInclude(v => v.InventoryItem)
                .FirstOrDefaultAsync(c => c.UserId == userId);

            if (userCart is null || userCart.CartItems.Count == 0)
                return ServiceResult<Order>.Fail("Giỏ hàng của bạn đang trống.");

            foreach (var ci in userCart.CartItems)
                requestedLines.Add((ci.Variant, ci.Quantity));
        }

        // Validate product availability and stock
        foreach (var (variant, qty) in requestedLines)
        {
            if (!variant.IsActive || variant.Product.Status != (byte)ProductStatus.Active)
                return ServiceResult<Order>.Fail($"Sản phẩm {variant.Product.Name} đã ngừng bán.");

            var inv = variant.InventoryItem;
            var available = inv is null ? 0 : (inv.QuantityOnHand - inv.QuantityReserved);
            if (qty > available)
                return ServiceResult<Order>.Fail($"Sản phẩm {variant.Product.Name} ({variant.Sku}) chỉ còn {Math.Max(0, available)} sản phẩm khả dụng.");
        }

        var subTotal = requestedLines.Sum(l => l.Variant.Price * l.Quantity);
        var totalWeight = requestedLines.Sum(l => l.Variant.WeightGram * l.Quantity);
        var (region, shippingFee) = _shippingCalculator.Calculate(model.Province, totalWeight);

        decimal discount = 0m;
        Voucher? appliedVoucher = null;

        if (!string.IsNullOrWhiteSpace(model.VoucherCode))
        {
            var voucherResult = await _voucherService.ValidateAndComputeAsync(model.VoucherCode, userId, subTotal, shippingFee);
            if (!voucherResult.Success)
                return ServiceResult<Order>.Fail(voucherResult.Message);

            appliedVoucher = voucherResult.Data.Voucher;
            discount = voucherResult.Data.DiscountAmount;
        }

        var totalAmount = Math.Max(0m, subTotal + shippingFee - discount);
        var isOnlinePayment = model.PaymentMethod is PaymentMethodType.VNPay or PaymentMethodType.MoMo or PaymentMethodType.BankTransfer;
        var initialStatus = isOnlinePayment ? OrderStatus.PendingPayment : OrderStatus.PendingConfirmation;
        var requiresCallConfirm = model.PaymentMethod == PaymentMethodType.COD && totalAmount > _settings.CodCallConfirmThreshold;

        var now = DateTime.UtcNow;
        var orderId = Guid.NewGuid();
        var orderCode = $"DH{DateTime.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(100, 999)}";

        var order = new Order
        {
            Id = orderId,
            OrderCode = orderCode,
            UserId = userId,
            VoucherId = appliedVoucher?.Id,
            Status = (byte)initialStatus,
            PaymentMethod = (byte)model.PaymentMethod,
            RequiresCallConfirm = requiresCallConfirm,
            SubTotal = subTotal,
            ShippingFee = shippingFee,
            DiscountAmount = discount,
            TotalAmount = totalAmount,
            ShippingRecipientName = model.RecipientName.Trim(),
            ShippingPhone = model.PhoneNumber.Trim(),
            ShippingFullAddress = $"{model.StreetAddress.Trim()}, {model.Ward.Trim()}, {model.District.Trim()}, {model.Province.Trim()}",
            Note = model.Note?.Trim(),
            CreatedAt = now
        };

        _db.Orders.Add(order);

        // Price snapshot and stock reservation with configurable expiration for online payment
        var reserveExpire = isOnlinePayment ? now.AddMinutes(_settings.PaymentReservationMinutes) : now.AddDays(_settings.ReturnWindowDays);
        foreach (var (variant, qty) in requestedLines)
        {
            var info = string.Join(" / ", new[] { variant.Size, variant.Color }.Where(s => !string.IsNullOrWhiteSpace(s)));
            _db.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                VariantId = variant.Id,
                ProductName = variant.Product.Name,
                Sku = variant.Sku,
                VariantInfo = string.IsNullOrWhiteSpace(info) ? null : info,
                UnitPrice = variant.Price,
                Quantity = qty
            });

            var inv = variant.InventoryItem!;
            inv.QuantityReserved += qty;
            inv.UpdatedAt = now;

            _db.StockReservations.Add(new StockReservation
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                VariantId = variant.Id,
                Quantity = qty,
                Status = (byte)ReservationStatus.Active,
                ExpiresAt = reserveExpire,
                CreatedAt = now
            });
        }

        // Record voucher usage
        if (appliedVoucher is not null)
        {
            appliedVoucher.CurrentUses += 1;
            _db.VoucherUsages.Add(new VoucherUsage
            {
                Id = Guid.NewGuid(),
                VoucherId = appliedVoucher.Id,
                UserId = userId,
                OrderId = orderId,
                UsedAt = now
            });
        }

        // Initial Payment record
        _db.Payments.Add(new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            PaymentMethod = (byte)model.PaymentMethod,
            Amount = totalAmount,
            Status = (byte)PaymentStatus.Pending,
            IdempotencyKey = $"INIT-{orderCode}-{Guid.NewGuid():N}",
            CreatedAt = now
        });

        // Initial Shipment quote
        _db.Shipments.Add(new Shipment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            ShippingRegion = region,
            TotalWeightGram = totalWeight,
            ShippingFee = shippingFee,
            Status = (byte)ShipmentStatus.Pending
        });

        // Record initial status history
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = orderId,
            FromStatus = null,
            ToStatus = (byte)initialStatus,
            ChangedByUserId = userId,
            Reason = isOnlinePayment
                ? "Tạo đơn hàng, giữ tồn kho 30 phút chờ thanh toán online"
                : (requiresCallConfirm ? "Tạo đơn COD trên 5.000.000₫, chờ gọi xác nhận" : "Tạo đơn hàng COD"),
            ChangedAt = now
        });

        if (userCart is not null)
        {
            _db.CartItems.RemoveRange(userCart.CartItems);
            userCart.UpdatedAt = now;
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();

        return ServiceResult<Order>.Ok(order, $"Đặt hàng thành công! Mã đơn: {order.OrderCode}");
    }

    public async Task<List<OrderSummaryViewModel>> GetUserOrdersAsync(Guid userId, byte? statusFilter = null, string? q = null)
    {
        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
            .Include(o => o.OrderStatusHistories)
            .Include(o => o.Payments)
            .Where(o => o.UserId == userId)
            .AsQueryable();

        if (statusFilter.HasValue)
            query = query.Where(o => o.Status == statusFilter.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderCode.Contains(term) || o.OrderItems.Any(i => i.ProductName.Contains(term)));
        }

        var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        return orders.Select(MapSummary).ToList();
    }

    public async Task<ServiceResult<int>> ReorderAsync(Guid userId, string orderCode, CartService cartService)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderCode == orderCode && o.UserId == userId);

        if (order is null) return ServiceResult<int>.Fail("Không tìm thấy đơn hàng.");

        int addedCount = 0;
        foreach (var item in order.OrderItems)
        {
            var res = await cartService.AddToCartAsync(userId, item.VariantId, item.Quantity);
            if (res.Success) addedCount++;
        }

        if (addedCount == 0)
            return ServiceResult<int>.Fail("Các sản phẩm trong đơn này hiện đã hết hàng hoặc ngừng kinh doanh.");

        return ServiceResult<int>.Ok(addedCount, $"Đã thêm {addedCount} sản phẩm từ đơn #{orderCode} vào giỏ hàng.");
    }

    public async Task<ServiceResult> UpdateShipmentTrackingAsync(Guid actorUserId, string orderCode, string carrierName, string trackingNumber)
    {
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Shipping)
            return ServiceResult.Fail("Chỉ cập nhật mã vận đơn khi đơn đang giao hàng.");

        var shipment = order.Shipments.FirstOrDefault();
        if (shipment is null) return ServiceResult.Fail("Không tìm thấy thông tin vận chuyển.");

        shipment.CarrierName = string.IsNullOrWhiteSpace(carrierName) ? shipment.CarrierName : carrierName.Trim();
        shipment.TrackingNumber = string.IsNullOrWhiteSpace(trackingNumber) ? shipment.TrackingNumber : trackingNumber.Trim();

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = order.Status,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = $"Cập nhật vận chuyển: {shipment.CarrierName} (Mã vận đơn: {shipment.TrackingNumber})",
            ChangedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã cập nhật thông tin vận chuyển.");
    }

    public async Task<List<OrderSummaryViewModel>> GetAllOrdersForStaffAsync(byte? statusFilter = null, string? q = null)
    {
        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.OrderItems)
            .Include(o => o.OrderStatusHistories)
            .Include(o => o.Payments)
            .AsQueryable();

        if (statusFilter.HasValue)
            query = query.Where(o => o.Status == statusFilter.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderCode.Contains(term) || o.ShippingPhone.Contains(term) || o.ShippingRecipientName.Contains(term));
        }

        var list = await query.OrderByDescending(o => o.CreatedAt).Take(200).ToListAsync();
        return list.Select(MapSummary).ToList();
    }

    public async Task<OrderDetailViewModel?> GetOrderDetailAsync(string orderCode, Guid? restrictToUserId = null)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Voucher)
            .Include(o => o.OrderItems)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .Include(o => o.StockReservations)
            .Include(o => o.OrderStatusHistories).ThenInclude(h => h.ChangedByUser)
            .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

        if (order is null) return null;
        if (restrictToUserId.HasValue && order.UserId != restrictToUserId.Value) return null;

        var status = (OrderStatus)order.Status;
        var hasPendingReturn = HasPendingReturnRequest(order.OrderStatusHistories);
        var withinReturnWindow = status == OrderStatus.Delivered
            && order.DeliveredAt.HasValue
            && DateTime.UtcNow <= order.DeliveredAt.Value.AddDays(_settings.ReturnWindowDays);

        return new OrderDetailViewModel
        {
            Order = order,
            CanCustomerCancel = status is OrderStatus.PendingConfirmation or OrderStatus.Confirmed,
            CanCustomerRequestReturn = withinReturnWindow && !hasPendingReturn,
            HasPendingReturnRequest = hasPendingReturn,
            PaymentExpiresAt = order.StockReservations
                .Where(r => r.Status == (byte)ReservationStatus.Active)
                .Select(r => (DateTime?)r.ExpiresAt)
                .FirstOrDefault()
        };
    }

    public async Task<ServiceResult> ConfirmOrderAsync(Guid actorUserId, string orderCode, bool callConfirmed, string? reason = null)
    {
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.PendingConfirmation)
            return ServiceResult.Fail("Chỉ xác nhận được đơn đang ở trạng thái Chờ xác nhận.");

        if (order.RequiresCallConfirm && !callConfirmed)
            return ServiceResult.Fail("Đơn COD trên 5.000.000₫ bắt buộc nhân viên xác nhận đã gọi khách.");

        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Confirmed;
        order.UpdatedAt = DateTime.UtcNow;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(reason)
                ? (order.RequiresCallConfirm ? "Đã gọi điện xác nhận COD > 5tr và duyệt đơn" : "Nhân viên xác nhận đơn")
                : reason.Trim(),
            ChangedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã xác nhận đơn {order.OrderCode}.");
    }

    public async Task<ServiceResult> PackOrderAsync(Guid actorUserId, string orderCode)
    {
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Confirmed)
            return ServiceResult.Fail("Chỉ có thể đóng gói đơn đã được xác nhận.");

        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Packing;
        order.UpdatedAt = DateTime.UtcNow;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = "Bắt đầu đóng gói đơn hàng",
            ChangedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đơn {order.OrderCode} đang được đóng gói.");
    }

    public async Task<ServiceResult> HandOverToCarrierAsync(Guid actorUserId, string orderCode, string carrierName, string trackingNumber)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Packing)
            return ServiceResult.Fail("Đơn hàng phải ở trạng thái Đang đóng gói trước khi bàn giao vận chuyển.");

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Shipping;
        order.UpdatedAt = now;

        // Consume active StockReservations and deduct QuantityOnHand (Section 3.7: xuất kho tự động theo đơn)
        foreach (var res in order.StockReservations.Where(r => r.Status == (byte)ReservationStatus.Active))
        {
            var inv = await _db.InventoryItems.FirstAsync(i => i.VariantId == res.VariantId);
            inv.QuantityReserved = Math.Max(0, inv.QuantityReserved - res.Quantity);
            inv.QuantityOnHand = Math.Max(0, inv.QuantityOnHand - res.Quantity);
            inv.UpdatedAt = now;

            res.Status = (byte)ReservationStatus.Consumed;

            _db.StockMovements.Add(new StockMovement
            {
                VariantId = res.VariantId,
                MovementType = (byte)StockMovementType.StockOut,
                QuantityChange = -res.Quantity,
                ReferenceOrderId = order.Id,
                Note = $"Xuất kho tự động khi bàn giao đơn {order.OrderCode}",
                CreatedByUserId = actorUserId,
                CreatedAt = now
            });
        }

        var shipment = order.Shipments.FirstOrDefault();
        if (shipment is null)
        {
            shipment = new Shipment
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                ShippingFee = order.ShippingFee
            };
            _db.Shipments.Add(shipment);
        }

        shipment.CarrierName = string.IsNullOrWhiteSpace(carrierName) ? "Giao Hàng Nhanh" : carrierName.Trim();
        shipment.TrackingNumber = string.IsNullOrWhiteSpace(trackingNumber) ? $"GHN-{order.OrderCode}" : trackingNumber.Trim();
        shipment.Status = (byte)ShipmentStatus.InTransit;
        shipment.ShippedAt = now;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = $"Bàn giao {shipment.CarrierName} (Mã vận đơn: {shipment.TrackingNumber})",
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã bàn giao đơn {order.OrderCode} cho đơn vị vận chuyển.");
    }

    public async Task<ServiceResult> MarkDeliveredAsync(Guid actorUserId, string orderCode)
    {
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Shipping)
            return ServiceResult.Fail("Đơn hàng phải đang giao mới đánh dấu giao thành công được.");

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Delivered;
        order.DeliveredAt = now;
        order.UpdatedAt = now;

        foreach (var sh in order.Shipments)
        {
            sh.Status = (byte)ShipmentStatus.Delivered;
            sh.DeliveredAt = now;
        }

        if (order.PaymentMethod == (byte)PaymentMethodType.COD)
        {
            var pendingCod = order.Payments.FirstOrDefault(p => p.Status == (byte)PaymentStatus.Pending);
            if (pendingCod is not null)
            {
                pendingCod.Status = (byte)PaymentStatus.Paid;
                pendingCod.PaidAt = now;
                pendingCod.TransactionCode ??= $"COD-{order.OrderCode}";
            }
        }

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = "Giao hàng thành công",
            ChangedAt = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đơn {order.OrderCode} đã giao thành công.");
    }

    public async Task<ServiceResult> MarkDeliveryFailedAsync(Guid actorUserId, string orderCode, string reason)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Shipping)
            return ServiceResult.Fail("Chỉ đơn đang giao mới cập nhật giao thất bại.");

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.DeliveryFailed;
        order.UpdatedAt = now;

        foreach (var sh in order.Shipments) sh.Status = (byte)ShipmentStatus.Failed;

        await RestoreOrderInventoryAsync(order, actorUserId, "Hoàn kho do giao hàng thất bại");
        RefundPaidPayments(order);

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(reason) ? "Giao hàng thất bại, đã hoàn kho" : reason.Trim(),
            ChangedAt = now
        });

        _auditService.AddLog(actorUserId, "DeliveryFailed", "Order", order.Id.ToString(),
            new { Status = oldStatus }, new { Status = order.Status, Reason = reason });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã đánh dấu giao thất bại & hoàn kho cho đơn {order.OrderCode}.");
    }

    public async Task<ServiceResult> CancelOrderAsync(Guid actorUserId, string orderCode, string reason, bool isStaff)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (!isStaff && order.UserId != actorUserId)
            return ServiceResult.Fail("Bạn không có quyền hủy đơn hàng này.");

        var currentStatus = (OrderStatus)order.Status;
        if (!isStaff)
        {
            if (currentStatus is not (OrderStatus.PendingConfirmation or OrderStatus.Confirmed))
                return ServiceResult.Fail("Khách hàng chỉ được hủy đơn khi trạng thái là Chờ xác nhận hoặc Đã xác nhận.");
        }
        else
        {
            if (currentStatus is not (OrderStatus.PendingPayment or OrderStatus.PendingConfirmation or OrderStatus.Confirmed))
                return ServiceResult.Fail("Chỉ có thể hủy đơn trước khi đóng gói/vận chuyển.");
        }

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Cancelled;
        order.UpdatedAt = now;

        await RestoreOrderInventoryAsync(order, actorUserId, $"Hoàn kho do hủy đơn {order.OrderCode}");
        RefundPaidPayments(order);

        var usage = await _db.VoucherUsages.FirstOrDefaultAsync(u => u.OrderId == order.Id);
        if (usage is not null)
        {
            var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.Id == usage.VoucherId);
            if (voucher is not null && voucher.CurrentUses > 0) voucher.CurrentUses -= 1;
            _db.VoucherUsages.Remove(usage);
        }

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(reason) ? "Hủy đơn hàng" : reason.Trim(),
            ChangedAt = now
        });

        _auditService.AddLog(actorUserId, "CancelOrder", "Order", order.Id.ToString(),
            new { order.OrderCode, Status = oldStatus }, new { order.OrderCode, Status = order.Status, Reason = reason });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã hủy đơn {order.OrderCode} và hoàn tồn kho.");
    }

    public async Task<ServiceResult> RequestReturnAsync(Guid userId, string orderCode, string reason, bool isIntact)
    {
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null || order.UserId != userId)
            return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Delivered || !order.DeliveredAt.HasValue)
            return ServiceResult.Fail("Chỉ được yêu cầu đổi trả với đơn đã giao thành công.");

        if (DateTime.UtcNow > order.DeliveredAt.Value.AddDays(_settings.ReturnWindowDays))
            return ServiceResult.Fail($"Đã quá thời hạn {_settings.ReturnWindowDays} ngày kể từ ngày giao thành công.");

        if (!isIntact)
            return ServiceResult.Fail("Sản phẩm đổi trả phải còn nguyên tình trạng, tem mác và phụ kiện.");

        if (HasPendingReturnRequest(order.OrderStatusHistories))
            return ServiceResult.Fail("Đơn hàng đã có yêu cầu đổi trả đang chờ nhân viên xử lý.");

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = order.Status,
            ToStatus = order.Status,
            ChangedByUserId = userId,
            Reason = $"{DomainDisplayExtensions.ReturnRequestPrefix} {reason.Trim()}",
            ChangedAt = DateTime.UtcNow
        });

        _auditService.AddLog(userId, "RequestReturn", "Order", order.Id.ToString(),
            null, new { order.OrderCode, Reason = reason });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã gửi yêu cầu đổi trả. Nhân viên sẽ kiểm tra và xử lý.");
    }

    public async Task<ServiceResult> ProcessReturnAsync(Guid actorUserId, string orderCode, bool approve, string reason)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var order = await LoadOrderForTransitionAsync(orderCode);
        if (order is null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");

        if (order.Status != (byte)OrderStatus.Delivered)
            return ServiceResult.Fail("Chỉ xử lý đổi trả cho đơn đang ở trạng thái Giao thành công.");

        if (!order.DeliveredAt.HasValue || DateTime.UtcNow > order.DeliveredAt.Value.AddDays(_settings.ReturnWindowDays))
            return ServiceResult.Fail($"Đơn đã quá hạn đổi trả {_settings.ReturnWindowDays} ngày.");

        var now = DateTime.UtcNow;
        if (!approve)
        {
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                FromStatus = order.Status,
                ToStatus = order.Status,
                ChangedByUserId = actorUserId,
                Reason = $"{DomainDisplayExtensions.ReturnRejectPrefix} {reason.Trim()}",
                ChangedAt = now
            });
            _auditService.AddLog(actorUserId, "RejectReturn", "Order", order.Id.ToString(), null, new { order.OrderCode, reason });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã từ chối yêu cầu đổi trả cho đơn {order.OrderCode}.");
        }

        var oldStatus = order.Status;
        order.Status = (byte)OrderStatus.Returned;
        order.UpdatedAt = now;

        foreach (var sh in order.Shipments) sh.Status = (byte)ShipmentStatus.Returned;

        await RestoreOrderInventoryAsync(order, actorUserId, $"Hoàn kho do đổi trả đơn {order.OrderCode}");
        RefundPaidPayments(order);

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = order.Status,
            ChangedByUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(reason) ? "Chấp nhận đổi trả, đã hoàn kho và hoàn tiền" : reason.Trim(),
            ChangedAt = now
        });

        _auditService.AddLog(actorUserId, "ProcessReturn", "Order", order.Id.ToString(),
            new { Status = oldStatus }, new { Status = order.Status, Reason = reason });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã hoàn trả đơn {order.OrderCode}, cộng lại tồn kho & hoàn tiền.");
    }

    /// <summary>
    /// Auto-cancel unpaid online payment orders after expiration and release stock reservations.
    /// </summary>
    public async Task<int> CancelExpiredOnlineOrdersAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredOrderIds = await _db.StockReservations
            .Where(r => r.Status == (byte)ReservationStatus.Active && r.ExpiresAt <= now && r.Order.Status == (byte)OrderStatus.PendingPayment)
            .Select(r => r.OrderId)
            .Distinct()
            .ToListAsync(ct);

        if (expiredOrderIds.Count == 0) return 0;

        int cancelled = 0;
        foreach (var orderId in expiredOrderIds)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var order = await _db.Orders
                .Include(o => o.StockReservations)
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (order is null || order.Status != (byte)OrderStatus.PendingPayment)
            {
                await tx.RollbackAsync(ct);
                continue;
            }

            var oldStatus = order.Status;
            order.Status = (byte)OrderStatus.Cancelled;
            order.UpdatedAt = now;

            await RestoreOrderInventoryAsync(order, null, "Hủy tự động do quá hạn thanh toán 30 phút");
            foreach (var p in order.Payments.Where(p => p.Status == (byte)PaymentStatus.Pending))
                p.Status = (byte)PaymentStatus.Failed;

            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                FromStatus = oldStatus,
                ToStatus = order.Status,
                ChangedByUserId = null,
                Reason = "Hệ thống tự hủy đơn chưa thanh toán sau 30 phút & trả lại tồn kho",
                ChangedAt = now
            });

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            cancelled++;
        }

        if (cancelled > 0) _catalogService.InvalidateCatalogCache();
        return cancelled;
    }

    private async Task RestoreOrderInventoryAsync(Order order, Guid? actorUserId, string note)
    {
        var now = DateTime.UtcNow;
        foreach (var res in order.StockReservations)
        {
            var inv = await _db.InventoryItems.FirstOrDefaultAsync(i => i.VariantId == res.VariantId);
            if (inv is null) continue;

            if (res.Status == (byte)ReservationStatus.Active)
            {
                inv.QuantityReserved = Math.Max(0, inv.QuantityReserved - res.Quantity);
                inv.UpdatedAt = now;
                res.Status = (byte)ReservationStatus.Released;
            }
            else if (res.Status == (byte)ReservationStatus.Consumed)
            {
                inv.QuantityOnHand += res.Quantity;
                inv.UpdatedAt = now;
                res.Status = (byte)ReservationStatus.Released;

                _db.StockMovements.Add(new StockMovement
                {
                    VariantId = res.VariantId,
                    MovementType = (byte)StockMovementType.ReturnIn,
                    QuantityChange = res.Quantity,
                    ReferenceOrderId = order.Id,
                    Note = note,
                    CreatedByUserId = actorUserId,
                    CreatedAt = now
                });
            }
        }
    }

    private static void RefundPaidPayments(Order order)
    {
        foreach (var p in order.Payments)
        {
            if (p.Status == (byte)PaymentStatus.Paid)
                p.Status = (byte)PaymentStatus.Refunded;
            else if (p.Status == (byte)PaymentStatus.Pending)
                p.Status = (byte)PaymentStatus.Failed;
        }
    }

    private Task<Order?> LoadOrderForTransitionAsync(string orderCode) =>
        _db.Orders
            .Include(o => o.StockReservations)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .Include(o => o.OrderStatusHistories)
            .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

    public static bool HasPendingReturnRequest(IEnumerable<OrderStatusHistory> histories)
    {
        var lastReturnEvent = histories
            .Where(h => h.Reason != null &&
                        (h.Reason.StartsWith(DomainDisplayExtensions.ReturnRequestPrefix) ||
                         h.Reason.StartsWith(DomainDisplayExtensions.ReturnRejectPrefix) ||
                         h.ToStatus == (byte)OrderStatus.Returned))
            .OrderByDescending(h => h.ChangedAt)
            .FirstOrDefault();

        return lastReturnEvent?.Reason?.StartsWith(DomainDisplayExtensions.ReturnRequestPrefix) == true;
    }

    private static OrderSummaryViewModel MapSummary(Order o) => new()
    {
        Id = o.Id,
        OrderCode = o.OrderCode,
        Status = o.Status,
        PaymentMethod = o.PaymentMethod,
        RequiresCallConfirm = o.RequiresCallConfirm,
        TotalAmount = o.TotalAmount,
        CreatedAt = o.CreatedAt,
        DeliveredAt = o.DeliveredAt,
        CustomerName = o.ShippingRecipientName,
        CustomerEmail = o.User?.Email ?? string.Empty,
        ShippingPhone = o.ShippingPhone,
        ItemCount = o.OrderItems.Sum(i => i.Quantity),
        HasPendingReturnRequest = HasPendingReturnRequest(o.OrderStatusHistories),
        IsPaid = o.Payments.Any(p => p.Status == (byte)PaymentStatus.Paid)
    };
}
