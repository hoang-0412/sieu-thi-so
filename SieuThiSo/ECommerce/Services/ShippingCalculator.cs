namespace ECommerce.Services;

public class ShippingCalculator
{
    public (string Region, decimal Fee) Calculate(string? province, int totalWeightGram)
    {
        var region = ClassifyRegion(province);
        var baseFee = region switch
        {
            "Nội thành HN/HCM" => 22000m,
            "Thành phố trực thuộc TW" => 30000m,
            _ => 38000m
        };

        var extraWeight = Math.Max(0, totalWeightGram - 1000);
        var extraUnits = (int)Math.Ceiling(extraWeight / 500.0);
        var weightSurcharge = extraUnits * 5000m;

        return (region, baseFee + weightSurcharge);
    }

    public static string ClassifyRegion(string? province)
    {
        if (string.IsNullOrWhiteSpace(province)) return "Liên tỉnh";
        var p = province.Trim().ToLowerInvariant();
        if (p.Contains("hồ chí minh") || p.Contains("hcm") || p.Contains("hà nội") || p.Contains("ha noi"))
            return "Nội thành HN/HCM";
        if (p.Contains("đà nẵng") || p.Contains("hải phòng") || p.Contains("cần thơ") || p.Contains("bình dương") || p.Contains("đồng nai"))
            return "Thành phố trực thuộc TW";
        return "Liên tỉnh";
    }
}
