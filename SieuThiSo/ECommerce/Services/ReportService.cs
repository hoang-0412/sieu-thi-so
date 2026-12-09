using System.Text;
using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class ReportService
{
    private readonly EcommerceDbContext _db;
    private readonly InventoryService _inventoryService;

    public ReportService(EcommerceDbContext db, InventoryService inventoryService)
    {
        _db = db;
        _inventoryService = inventoryService;
    }

    public async Task<DashboardReportViewModel> GetDashboardReportAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var nowUtc = DateTime.UtcNow;
        var todayStart = nowUtc.Date;
        var monthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var last14Days = todayStart.AddDays(-13);

        var rangeFrom = fromDate?.Date ?? DateTime.Today.AddDays(-30);
        var rangeTo = toDate?.Date ?? DateTime.Today;
        if (rangeTo < rangeFrom) (rangeFrom, rangeTo) = (rangeTo, rangeFrom);

        var utcFrom = DateTime.SpecifyKind(rangeFrom, DateTimeKind.Local).ToUniversalTime();
        var utcToExclusive = DateTime.SpecifyKind(rangeTo.AddDays(1), DateTimeKind.Local).ToUniversalTime();

        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Variant)
            .ToListAsync();

        var filteredOrders = orders
            .Where(o => o.CreatedAt >= utcFrom && o.CreatedAt < utcToExclusive)
            .ToList();

        var validAllOrders = orders
            .Where(o => o.Status is not ((byte)OrderStatus.Cancelled or (byte)OrderStatus.DeliveryFailed or (byte)OrderStatus.Returned))
            .ToList();

        var validFilteredOrders = filteredOrders
            .Where(o => o.Status is not ((byte)OrderStatus.Cancelled or (byte)OrderStatus.DeliveryFailed or (byte)OrderStatus.Returned))
            .ToList();

        var totalRevenue = validFilteredOrders.Sum(o => o.TotalAmount);
        var todayRevenue = validAllOrders.Where(o => o.CreatedAt >= todayStart).Sum(o => o.TotalAmount);
        var monthRevenue = validAllOrders.Where(o => o.CreatedAt >= monthStart).Sum(o => o.TotalAmount);

        var dailyPoints = Enumerable.Range(0, 14)
            .Select(offset => last14Days.AddDays(offset))
            .Select(day =>
            {
                var dayEnd = day.AddDays(1);
                var dayOrders = validAllOrders.Where(o => o.CreatedAt >= day && o.CreatedAt < dayEnd).ToList();
                return new RevenuePointViewModel
                {
                    Label = day.ToLocalTime().ToString("dd/MM"),
                    Revenue = dayOrders.Sum(o => o.TotalAmount),
                    OrderCount = dayOrders.Count
                };
            })
            .ToList();

        var monthlyPoints = Enumerable.Range(0, 6)
            .Select(i => monthStart.AddMonths(-5 + i))
            .Select(mStart =>
            {
                var mEnd = mStart.AddMonths(1);
                var mOrders = validAllOrders.Where(o => o.CreatedAt >= mStart && o.CreatedAt < mEnd).ToList();
                return new RevenuePointViewModel
                {
                    Label = mStart.ToString("MM/yyyy"),
                    Revenue = mOrders.Sum(o => o.TotalAmount),
                    OrderCount = mOrders.Count
                };
            })
            .ToList();

        var topProducts = validFilteredOrders
            .SelectMany(o => o.OrderItems)
            .GroupBy(oi => new { oi.Variant.ProductId, oi.ProductName, oi.Sku })
            .Select(g => new TopProductReportViewModel
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.ProductName,
                Sku = g.Key.Sku,
                QuantitySold = g.Sum(x => x.Quantity),
                TotalRevenue = g.Sum(x => x.UnitPrice * x.Quantity)
            })
            .OrderByDescending(x => x.QuantitySold)
            .Take(8)
            .ToList();

        var ordersByStatus = Enum.GetValues<OrderStatus>()
            .Select(st =>
            {
                var list = filteredOrders.Where(o => o.Status == (byte)st).ToList();
                return new OrderStatusCountViewModel
                {
                    Status = (byte)st,
                    StatusName = st.ToVietnamese(),
                    Count = list.Count,
                    TotalAmount = list.Sum(o => o.TotalAmount)
                };
            })
            .ToList();

        var vouchers = await _db.Vouchers.AsNoTracking().ToListAsync();
        var voucherPerf = vouchers.Select(v =>
        {
            var vOrders = validFilteredOrders.Where(o => o.VoucherId == v.Id).ToList();
            return new VoucherReportViewModel
            {
                Id = v.Id,
                Code = v.Code,
                DiscountType = v.DiscountType,
                CurrentUses = v.CurrentUses,
                MaxTotalUses = v.MaxTotalUses,
                TotalDiscountGiven = vOrders.Sum(o => o.DiscountAmount),
                RevenueGenerated = vOrders.Sum(o => o.TotalAmount)
            };
        }).OrderByDescending(v => v.CurrentUses).ToList();

        var lowStock = await _inventoryService.ListLowStockItemsAsync();
        var activeProductsCount = await _db.Products.CountAsync(p => p.Status == (byte)ProductStatus.Active);

        var invSummary = await _db.InventoryItems
            .AsNoTracking()
            .Include(i => i.Variant)
            .Select(i => new { i.QuantityOnHand, i.QuantityReserved, i.Variant.Price })
            .ToListAsync();

        var recentLogs = await _db.AuditLogs
            .AsNoTracking()
            .Include(a => a.User)
            .OrderByDescending(a => a.CreatedAt)
            .Take(20)
            .ToListAsync();

        return new DashboardReportViewModel
        {
            TotalRevenue = totalRevenue,
            TodayRevenue = todayRevenue,
            MonthRevenue = monthRevenue,
            TotalOrders = filteredOrders.Count,
            PendingOrdersCount = orders.Count(o => o.Status is (byte)OrderStatus.PendingPayment or (byte)OrderStatus.PendingConfirmation),
            LowStockCount = lowStock.Count,
            ActiveProductsCount = activeProductsCount,
            FromDate = rangeFrom,
            ToDate = rangeTo,
            TotalSkus = invSummary.Count,
            TotalOnHand = invSummary.Sum(i => i.QuantityOnHand),
            TotalReserved = invSummary.Sum(i => i.QuantityReserved),
            TotalInventoryValue = invSummary.Sum(i => i.QuantityOnHand * i.Price),
            DailyRevenue = dailyPoints,
            MonthlyRevenue = monthlyPoints,
            TopProducts = topProducts,
            OrdersByStatus = ordersByStatus,
            VoucherPerformance = voucherPerf,
            LowStockItems = lowStock,
            RecentAuditLogs = recentLogs
        };
    }

    public async Task<byte[]> ExportRevenueCsvAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var rangeFrom = fromDate?.Date ?? DateTime.Today.AddDays(-30);
        var rangeTo = toDate?.Date ?? DateTime.Today;
        if (rangeTo < rangeFrom) (rangeFrom, rangeTo) = (rangeTo, rangeFrom);

        var utcFrom = DateTime.SpecifyKind(rangeFrom, DateTimeKind.Local).ToUniversalTime();
        var utcToExclusive = DateTime.SpecifyKind(rangeTo.AddDays(1), DateTimeKind.Local).ToUniversalTime();

        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Voucher)
            .Where(o => o.CreatedAt >= utcFrom && o.CreatedAt < utcToExclusive)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("MaDon,NgayDat,KhachHang,DienThoai,PhuongThuc,TrangThai,MaGiamGia,TamTinh,PhiVanChuyen,GiamGia,TongTien");
        foreach (var o in orders)
        {
            var statusName = ((OrderStatus)o.Status).ToVietnamese();
            var pmName = ((PaymentMethodType)o.PaymentMethod).ToVietnamese();
            sb.AppendLine(string.Join(",",
                Csv(o.OrderCode),
                Csv(o.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")),
                Csv(o.ShippingRecipientName),
                Csv(o.ShippingPhone),
                Csv(pmName),
                Csv(statusName),
                Csv(o.Voucher?.Code ?? ""),
                o.SubTotal.ToString("0"),
                o.ShippingFee.ToString("0"),
                o.DiscountAmount.ToString("0"),
                o.TotalAmount.ToString("0")));
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
