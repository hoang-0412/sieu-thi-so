namespace ECommerce.Configuration;

public class StoreSettings
{
    public const string SectionName = "StoreSettings";

    public string StoreName { get; set; } = "Siêu Thị Số";
    public string HotLine { get; set; } = "0965 551 664";
    public string SupportEmail { get; set; } = "hoangth04122005@gmail.com";
    public int PaymentReservationMinutes { get; set; } = 30;
    public int ReturnWindowDays { get; set; } = 7;
    public decimal CodCallConfirmThreshold { get; set; } = 5_000_000m;
}
