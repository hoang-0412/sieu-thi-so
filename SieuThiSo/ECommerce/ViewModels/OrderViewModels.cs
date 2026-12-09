using ECommerce.Models.Enums;

namespace ECommerce.ViewModels;

public class OrderSummaryViewModel
{
    public Guid Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public byte Status { get; set; }
    public byte PaymentMethod { get; set; }
    public bool RequiresCallConfirm { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string ShippingPhone { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public bool HasPendingReturnRequest { get; set; }
    public bool IsPaid { get; set; }
}

public class OrderDetailViewModel
{
    public ECommerce.Models.Order Order { get; set; } = null!;
    public bool CanCustomerCancel { get; set; }
    public bool CanCustomerRequestReturn { get; set; }
    public bool HasPendingReturnRequest { get; set; }
    public DateTime? PaymentExpiresAt { get; set; }
}

public class ServiceResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    public static ServiceResult Ok(string message = "Thành công") => new() { Success = true, Message = message };
    public static ServiceResult Fail(string message) => new() { Success = false, Message = message };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; set; }

    public static ServiceResult<T> Ok(T data, string message = "Thành công") =>
        new() { Success = true, Data = data, Message = message };

    public new static ServiceResult<T> Fail(string message) =>
        new() { Success = false, Message = message };
}

public class PaymentCallbackResult
{
    public bool Success { get; set; }
    public bool IsDuplicate { get; set; }
    public string Message { get; set; } = string.Empty;
    public string OrderCode { get; set; } = string.Empty;
    public byte OrderStatus { get; set; }
    public byte PaymentStatus { get; set; }
    public string? TransactionCode { get; set; }
}
