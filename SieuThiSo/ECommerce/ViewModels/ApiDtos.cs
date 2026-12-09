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
