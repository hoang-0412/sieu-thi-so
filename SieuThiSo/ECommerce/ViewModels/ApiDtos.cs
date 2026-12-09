using System.ComponentModel.DataAnnotations;
using ECommerce.Models.Enums;

namespace ECommerce.ViewModels;

public class ApiLoginRequest
{
    [Required]
    public string Identifier { get; set; } = string.Empty;
    [Required]
    public string Password { get; set; } = string.Empty;
}

public class ApiRegisterRequest
{
    [Required]
    public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    [Required, MinLength(6)]
    public string Password { get; set; } = string.Empty;
}

public class ApiForgotPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public class ApiResetPasswordRequest
{
    [Required]
    public string Token { get; set; } = string.Empty;
    [Required, MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;
}

public class ApiChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
    [Required, MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;
}

public class ApiCartItemRequest
{
    [Required]
    public Guid VariantId { get; set; }
    [Range(1, 1000)]
    public int Quantity { get; set; } = 1;
}

public class ApiUpdateCartQtyRequest
{
    [Range(0, 1000)]
    public int Quantity { get; set; }
}

public class ApiApplyVoucherRequest
{
    [Required]
    public string VoucherCode { get; set; } = string.Empty;
    [Range(0, 1000000000)]
    public decimal SubTotal { get; set; }
    public string? Province { get; set; }
}

public class ApiQuoteRequest
{
    public string Province { get; set; } = "TP. Hồ Chí Minh";
    public string? VoucherCode { get; set; }
    public PaymentMethodType PaymentMethod { get; set; } = PaymentMethodType.COD;
    public List<ApiOrderItemInput>? Items { get; set; }
}

public class ApiPlaceOrderRequest
{
    [Required]
    public string RecipientName { get; set; } = string.Empty;
    [Required]
    public string PhoneNumber { get; set; } = string.Empty;
    [Required]
    public string Province { get; set; } = string.Empty;
    [Required]
    public string District { get; set; } = string.Empty;
    [Required]
    public string Ward { get; set; } = string.Empty;
    [Required]
    public string StreetAddress { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? VoucherCode { get; set; }
    public PaymentMethodType PaymentMethod { get; set; } = PaymentMethodType.COD;
    public List<ApiOrderItemInput> Items { get; set; } = [];
}

public class ApiOrderItemInput
{
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
}

public class ApiPayOrderRequest
{
    public PaymentMethodType PaymentMethod { get; set; } = PaymentMethodType.VNPay;
    public string? IdempotencyKey { get; set; }
    public bool IsSuccess { get; set; } = true;
}

public class ApiReturnRequest
{
    [Required]
    public string Reason { get; set; } = string.Empty;
    public bool IsIntact { get; set; } = true;
}

public class ApiPaymentCallbackRequest
{
    [Required]
    public string OrderCode { get; set; } = string.Empty;
    [Required]
    public string IdempotencyKey { get; set; } = string.Empty;
    public PaymentMethodType PaymentMethod { get; set; } = PaymentMethodType.VNPay;
    public bool IsSuccess { get; set; } = true;
    public string? TransactionCode { get; set; }
    public decimal? Amount { get; set; }
}

public class ApiConfirmOrderRequest
{
    public bool CallConfirmed { get; set; }
    public string? Reason { get; set; }
}

public class ApiConfirmPaymentRequest
{
    public string? TransactionCode { get; set; }
}

public class ApiHandOverRequest
{
    [Required]
    public string CarrierName { get; set; } = "Giao Hàng Nhanh";
    [Required]
    public string TrackingNumber { get; set; } = string.Empty;
}

public class ApiReasonRequest
{
    public string? Reason { get; set; }
}

public class ApiProcessReturnRequest
{
    public bool Approve { get; set; }
    [Required]
    public string Reason { get; set; } = string.Empty;
}

public class ApiStockReceiptRequest
{
    [Required]
    public Guid VariantId { get; set; }
    [Range(1, 100000)]
    public int Quantity { get; set; }
    public string? Note { get; set; }
}

public class ApiStockAdjustRequest
{
    [Required]
    public Guid VariantId { get; set; }
    [Range(0, 1000000)]
    public int NewQuantityOnHand { get; set; }
    [Range(0, 100000)]
    public int MinThreshold { get; set; } = 5;
    [Required]
    public string Reason { get; set; } = string.Empty;
}

public class ApiUpdatePriceRequest
{
    [Range(0, 1000000000)]
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ApiAssignRoleRequest
{
    [Required]
    public string RoleName { get; set; } = string.Empty;
    public bool Grant { get; set; } = true;
}

public class ApiUserStatusRequest
{
    public bool IsActive { get; set; } = true;
    public bool UnlockLockout { get; set; } = true;
}
