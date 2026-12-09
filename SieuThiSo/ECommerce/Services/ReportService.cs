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

    public async Task<DashboardReportViewModel> GetDashboardReportAsync()
    {
        var nowUtc = DateTime.UtcNow;
        var todayStart = nowUtc.Date;
        var monthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var last14Days = todayStart.AddDays(-13);

        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Variant)
            .ToListAsync();

        var validOrders = orders
            .Where(o => o.Status is not ((byte)OrderStatus.Cancelled or (byte)OrderStatus.DeliveryFailed or (byte)OrderStatus.Returned))
            .ToList();

        var totalRevenue = validOrders.Sum(o => o.TotalAmount);
        var todayRevenue = validOrders.Where(o => o.CreatedAt >= todayStart).Sum(o => o.TotalAmount);
        var monthRevenue = validOrders.Where(o => o.CreatedAt >= monthStart).Sum(o => o.TotalAmount);

        var dailyPoints = Enumerable.Range(0, 14)
            .Select(offset => last14Days.AddDays(offset))
            .Select(day =>
            {
                var dayEnd = day.AddDays(1);
                var dayOrders = validOrders.Where(o => o.CreatedAt >= day && o.CreatedAt < dayEnd).ToList();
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
                var mOrders = validOrders.Where(o => o.CreatedAt >= mStart && o.CreatedAt < mEnd).ToList();
                return new RevenuePointViewModel
                {
                    Label = mStart.ToString("MM/yyyy"),
                    Revenue = mOrders.Sum(o => o.TotalAmount),
                    OrderCount = mOrders.Count
                };
            })
            .ToList();

        var topProducts = validOrders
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
                var list = orders.Where(o => o.Status == (byte)st).ToList();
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
            var vOrders = validOrders.Where(o => o.VoucherId == v.Id).ToList();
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
            TotalOrders = orders.Count,
            PendingOrdersCount = orders.Count(o => o.Status is (byte)OrderStatus.PendingPayment or (byte)OrderStatus.PendingConfirmation),
            LowStockCount = lowStock.Count,
            ActiveProductsCount = activeProductsCount,
            DailyRevenue = dailyPoints,
            MonthlyRevenue = monthlyPoints,
            TopProducts = topProducts,
            OrdersByStatus = ordersByStatus,
            VoucherPerformance = voucherPerf,
            LowStockItems = lowStock,
            RecentAuditLogs = recentLogs
        };
    }
}
