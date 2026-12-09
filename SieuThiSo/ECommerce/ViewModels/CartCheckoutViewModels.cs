using System.ComponentModel.DataAnnotations;
using ECommerce.Models.Enums;

namespace ECommerce.ViewModels;

public class CartItemViewModel
{
    public Guid CartItemId { get; set; }
    public Guid VariantId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSlug { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string VariantInfo { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = "/images/products/default.svg";
    public decimal UnitPrice { get; set; }
    public int WeightGram { get; set; }
    public int Quantity { get; set; }
    public int AvailableStock { get; set; }
    public bool IsOrderable { get; set; }
    public string? WarningMessage { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

public class CartViewModel
{
    public Guid CartId { get; set; }
    public List<CartItemViewModel> Items { get; set; } = [];
    public decimal SubTotal => Items.Where(i => i.IsOrderable).Sum(i => i.LineTotal);
    public int TotalQuantity => Items.Sum(i => i.Quantity);
    public int TotalWeightGram => Items.Where(i => i.IsOrderable).Sum(i => i.WeightGram * i.Quantity);
}

public class CheckoutViewModel
{
    public CartViewModel Cart { get; set; } = new();
    public List<ECommerce.Models.Address> SavedAddresses { get; set; } = [];
    public Guid? SelectedAddressId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên người nhận")]
    [StringLength(150)]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại nhận hàng")]
    [StringLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn hoặc nhập tỉnh/thành phố")]
    [StringLength(100)]
    public string Province { get; set; } = "TP. Hồ Chí Minh";

    [Required(ErrorMessage = "Vui lòng nhập quận/huyện")]
    [StringLength(100)]
    public string District { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập phường/xã")]
    [StringLength(100)]
    public string Ward { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ đường/số nhà")]
    [StringLength(255)]
    public string StreetAddress { get; set; } = string.Empty;

    public string? Note { get; set; }
    public string? VoucherCode { get; set; }
    public PaymentMethodType PaymentMethod { get; set; } = PaymentMethodType.COD;
    public bool SaveNewAddress { get; set; }

    public decimal EstimatedShippingFee { get; set; }
    public decimal EstimatedDiscount { get; set; }
    public decimal EstimatedTotal { get; set; }
    public string? VoucherMessage { get; set; }
    public bool VoucherApplied { get; set; }
    public List<ECommerce.Models.Voucher> AvailableVouchers { get; set; } = [];
}

public class CheckoutQuoteResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public decimal SubTotal { get; set; }
    public int TotalWeightGram { get; set; }
    public string ShippingRegion { get; set; } = string.Empty;
    public decimal ShippingFee { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public bool RequiresCallConfirm { get; set; }
    public Guid? VoucherId { get; set; }
}

public class PaymentGatewayViewModel
{
    public Guid OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public PaymentMethodType PaymentMethod { get; set; }
    public decimal TotalAmount { get; set; }
    public byte OrderStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string DefaultIdempotencyKey { get; set; } = string.Empty;
    public List<ECommerce.Models.Payment> Payments { get; set; } = [];
}
