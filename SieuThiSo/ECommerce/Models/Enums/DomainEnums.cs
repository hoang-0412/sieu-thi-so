namespace ECommerce.Models.Enums;

public static class RoleNames
{
    public const string Customer = "Customer";
    public const string Sales = "Sales";
    public const string Warehouse = "Warehouse";
    public const string Admin = "Admin";

    public static readonly string[] All = [Customer, Sales, Warehouse, Admin];

    public static string ToVietnamese(string roleName) => roleName switch
    {
        Customer => "Khách hàng",
        Sales => "Bán hàng",
        Warehouse => "Kho vận",
        Admin => "Quản trị viên",
        _ => roleName
    };
}

public enum ProductStatus : byte
{
    Draft = 0,        // Nháp
    Active = 1,       // Đang bán
    Discontinued = 2  // Ngừng bán
}

public enum OrderStatus : byte
{
    PendingPayment = 0,      // Chờ thanh toán
    PendingConfirmation = 1, // Chờ xác nhận
    Confirmed = 2,           // Đã xác nhận
    Packing = 3,             // Đang đóng gói
    Shipping = 4,            // Đang giao hàng
    Delivered = 5,           // Giao thành công
    DeliveryFailed = 6,      // Giao thất bại
    Cancelled = 7,           // Đã hủy
    Returned = 8             // Đã hoàn trả
}

public enum PaymentMethodType : byte
{
    COD = 1,
    BankTransfer = 2,
    VNPay = 3,
    MoMo = 4
}

public enum PaymentStatus : byte
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    Refunded = 3
}

/// <summary>
/// CK_Vouchers_Type allows only 1, 2, 3.
/// </summary>
public enum VoucherDiscountType : byte
{
    Percentage = 1,   // Giảm theo %
    FixedAmount = 2,  // Giảm số tiền cố định
    FreeShipping = 3  // Miễn phí vận chuyển
}

/// <summary>
/// IX_StockReservations_Expires filters Status = 0.
/// </summary>
public enum ReservationStatus : byte
{
    Active = 0,
    Consumed = 1,
    Released = 2
}

public enum StockMovementType : byte
{
    StockIn = 1,     // Nhập kho (+qty)
    StockOut = 2,    // Xuất kho theo đơn (-qty)
    Adjustment = 3,  // Kiểm kê / điều chỉnh (+/-qty)
    ReturnIn = 4     // Hoàn kho (+qty)
}

public enum ShipmentStatus : byte
{
    Pending = 0,
    InTransit = 1,
    Delivered = 2,
    Failed = 3,
    Returned = 4
}

public static class DomainDisplayExtensions
{
    public const string ReturnRequestPrefix = "[YÊU CẦU ĐỔI TRẢ]";
    public const string ReturnRejectPrefix = "[TỪ CHỐI ĐỔI TRẢ]";

    public static string ToVietnamese(this ProductStatus status) => status switch
    {
        ProductStatus.Draft => "Nháp",
        ProductStatus.Active => "Đang bán",
        ProductStatus.Discontinued => "Ngừng bán",
        _ => "Không xác định"
    };

    public static string ToVietnamese(this OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => "Chờ thanh toán",
        OrderStatus.PendingConfirmation => "Chờ xác nhận",
        OrderStatus.Confirmed => "Đã xác nhận",
        OrderStatus.Packing => "Đang đóng gói",
        OrderStatus.Shipping => "Đang giao hàng",
        OrderStatus.Delivered => "Giao thành công",
        OrderStatus.DeliveryFailed => "Giao thất bại",
        OrderStatus.Cancelled => "Đã hủy",
        OrderStatus.Returned => "Đã hoàn trả",
        _ => "Không xác định"
    };

    public static string ToBadgeClass(this OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => "badge-warning",
        OrderStatus.PendingConfirmation => "badge-info",
        OrderStatus.Confirmed => "badge-primary",
        OrderStatus.Packing => "badge-purple",
        OrderStatus.Shipping => "badge-indigo",
        OrderStatus.Delivered => "badge-success",
        OrderStatus.DeliveryFailed => "badge-danger",
        OrderStatus.Cancelled => "badge-secondary",
        OrderStatus.Returned => "badge-dark",
        _ => "badge-secondary"
    };

    public static string ToVietnamese(this PaymentMethodType method) => method switch
    {
        PaymentMethodType.COD => "Thanh toán khi nhận hàng (COD)",
        PaymentMethodType.BankTransfer => "Chuyển khoản ngân hàng",
        PaymentMethodType.VNPay => "Cổng thanh toán VNPay",
        PaymentMethodType.MoMo => "Ví điện tử MoMo",
        _ => "Khác"
    };

    public static string ToVietnamese(this PaymentStatus status) => status switch
    {
        PaymentStatus.Pending => "Chờ thanh toán",
        PaymentStatus.Paid => "Đã thanh toán",
        PaymentStatus.Failed => "Thất bại",
        PaymentStatus.Refunded => "Đã hoàn tiền",
        _ => "Khác"
    };

    public static string ToVietnamese(this VoucherDiscountType type) => type switch
    {
        VoucherDiscountType.Percentage => "Giảm theo %",
        VoucherDiscountType.FixedAmount => "Giảm số tiền cố định",
        VoucherDiscountType.FreeShipping => "Miễn phí vận chuyển",
        _ => "Khác"
    };

    public static string ToVietnamese(this StockMovementType type) => type switch
    {
        StockMovementType.StockIn => "Nhập kho",
        StockMovementType.StockOut => "Xuất kho theo đơn",
        StockMovementType.Adjustment => "Kiểm kê / điều chỉnh",
        StockMovementType.ReturnIn => "Hoàn nhập kho",
        _ => "Khác"
    };

    public static string FormatAuditAction(string action) => action switch
    {
        "UpdatePrice" => "Cập nhật giá",
        "CancelOrder" => "Hủy đơn hàng",
        "ProcessReturn" => "Duyệt đổi trả",
        "RejectReturn" => "Từ chối đổi trả",
        "RequestReturn" => "Yêu cầu đổi trả",
        "DeliveryFailed" => "Giao thất bại",
        "CreateStockReceipt" => "Nhập kho",
        "AdjustStock" => "Kiểm kê kho",
        "AssignRole" => "Phân quyền",
        "CreateUser" => "Tạo tài khoản",
        "LockUser" => "Khóa tài khoản",
        "UnlockUser" => "Mở khóa tài khoản",
        "PaymentCallback" => "Thanh toán",
        "CreateProduct" => "Tạo sản phẩm",
        "ChangeProductStatus" => "Đổi trạng thái SP",
        "CreateCategory" => "Tạo danh mục",
        "UpdateCategory" => "Sửa danh mục",
        "DeleteCategory" => "Xóa danh mục",
        "CreateBrand" => "Tạo thương hiệu",
        "UpdateBrand" => "Sửa thương hiệu",
        "DeleteBrand" => "Xóa thương hiệu",
        "CreateVoucher" => "Tạo mã giảm giá",
        "UpdateVoucher" => "Sửa mã giảm giá",
        "ToggleVoucher" => "Bật/tắt mã giảm giá",
        "AccountLockout" => "Tạm khóa đăng nhập",
        _ => action
    };
}
