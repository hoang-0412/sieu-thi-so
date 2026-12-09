namespace ECommerce.Configuration;

public class StoreSettings
{
    public const string SectionName = "StoreSettings";

    public string StoreName { get; set; } = "Siêu Thị Số";
    public string HotLine { get; set; } = "1900 6868";
    public string SupportEmail { get; set; } = "hotro@sieuthiso.vn";
    public int PaymentReservationMinutes { get; set; } = 30;
    public int ReturnWindowDays { get; set; } = 7;
    public decimal CodCallConfirmThreshold { get; set; } = 5_000_000m;
}
