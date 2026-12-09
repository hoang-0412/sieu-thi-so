using System.ComponentModel.DataAnnotations;
using ECommerce.Models.Enums;

namespace ECommerce.ViewModels;

public class RevenuePointViewModel
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int OrderCount { get; set; }
}

public class TopProductReportViewModel
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal TotalRevenue { get; set; }
}

public class OrderStatusCountViewModel
{
    public byte Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal TotalAmount { get; set; }
}

public class VoucherReportViewModel
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public byte DiscountType { get; set; }
    public int CurrentUses { get; set; }
    public int? MaxTotalUses { get; set; }
    public decimal TotalDiscountGiven { get; set; }
    public decimal RevenueGenerated { get; set; }
}

public class DashboardReportViewModel
{
    public decimal TotalRevenue { get; set; }
    public decimal TodayRevenue { get; set; }
    public decimal MonthRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrdersCount { get; set; }
    public int LowStockCount { get; set; }
    public int ActiveProductsCount { get; set; }
    public List<RevenuePointViewModel> DailyRevenue { get; set; } = [];
    public List<RevenuePointViewModel> MonthlyRevenue { get; set; } = [];
    public List<TopProductReportViewModel> TopProducts { get; set; } = [];
    public List<OrderStatusCountViewModel> OrdersByStatus { get; set; } = [];
    public List<VoucherReportViewModel> VoucherPerformance { get; set; } = [];
    public List<LowStockItemViewModel> LowStockItems { get; set; } = [];
    public List<ECommerce.Models.AuditLog> RecentAuditLogs { get; set; } = [];
}

public class LowStockItemViewModel
{
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string VariantInfo { get; set; } = string.Empty;
    public int QuantityOnHand { get; set; }
    public int QuantityReserved { get; set; }
    public int QuantityAvailable { get; set; }
    public int MinStockThreshold { get; set; }
    public bool IsLowStock => QuantityAvailable <= MinStockThreshold;
}

public class InventoryPageViewModel
{
    public List<LowStockItemViewModel> Items { get; set; } = [];
    public List<ECommerce.Models.StockMovement> RecentMovements { get; set; } = [];
    public bool OnlyLowStock { get; set; }
}

public class AdminProductFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên sản phẩm")]
    [StringLength(255)]
    public string Name { get; set; } = string.Empty;

    [StringLength(255)]
    public string? Slug { get; set; }

    public int? BrandId { get; set; }
    public string? Description { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public List<int> SelectedCategoryIds { get; set; } = [];
    public string? ImageUrl { get; set; }

    // Initial/primary variant when creating
    public string? InitialSku { get; set; }
    public string? InitialSize { get; set; }
    public string? InitialColor { get; set; }
    public decimal InitialPrice { get; set; } = 100000;
    public int InitialWeightGram { get; set; } = 300;
    public int InitialStock { get; set; } = 10;
}

public class AdminVariantCreateViewModel
{
    [Required]
    public Guid ProductId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập SKU")]
    [StringLength(100)]
    public string Sku { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Size { get; set; }

    [StringLength(50)]
    public string? Color { get; set; }

    [Range(0, 1000000000)]
    public decimal Price { get; set; }

    [Range(0, 100000)]
    public int WeightGram { get; set; } = 300;

    [Range(0, 100000)]
    public int InitialStock { get; set; }
}

public class AdminVoucherFormViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mã giảm giá")]
    [StringLength(50)]
    public string Code { get; set; } = string.Empty;

    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.Percentage;

    [Range(0, 100000000)]
    public decimal DiscountValue { get; set; }

    public decimal? MaxDiscountAmount { get; set; }

    [Range(0, 100000000)]
    public decimal MinOrderValue { get; set; }

    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(1);
    public int? MaxTotalUses { get; set; } = 100;

    [Range(1, 1000)]
    public int MaxUsesPerUser { get; set; } = 1;

    public bool IsActive { get; set; } = true;
}
