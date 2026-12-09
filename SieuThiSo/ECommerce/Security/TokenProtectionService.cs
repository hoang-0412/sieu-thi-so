using Microsoft.AspNetCore.DataProtection;

namespace ECommerce.Security;

public class TokenProtectionService
{
    private readonly IDataProtectionProvider _provider;

    public TokenProtectionService(IDataProtectionProvider provider)
    {
        _provider = provider;
    }

    public string CreateEmailConfirmationToken(Guid userId, string email)
    {
        var protector = _provider.CreateProtector("EmailConfirm");
        var expires = DateTime.UtcNow.AddHours(24).Ticks;
        return protector.Protect($"{userId}|{email}|{expires}");
    }

    public bool TryValidateEmailConfirmationToken(string token, out Guid userId, out string email)
    {
        userId = Guid.Empty;
        email = string.Empty;
        try
        {
            var protector = _provider.CreateProtector("EmailConfirm");
            var payload = protector.Unprotect(token).Split('|');
            if (payload.Length != 3) return false;
            if (!Guid.TryParse(payload[0], out userId)) return false;
            email = payload[1];
            if (!long.TryParse(payload[2], out var ticks)) return false;
            return new DateTime(ticks, DateTimeKind.Utc) >= DateTime.UtcNow;
        }
        catch
        {
            return false;
        }
    }

    public string CreatePasswordResetToken(Guid userId, string email)
    {
        var protector = _provider.CreateProtector("PasswordReset");
        var expires = DateTime.UtcNow.AddHours(2).Ticks;
        return protector.Protect($"{userId}|{email}|{expires}");
    }

    public bool TryValidatePasswordResetToken(string token, out Guid userId, out string email)
    {
        userId = Guid.Empty;
        email = string.Empty;
        try
        {
            var protector = _provider.CreateProtector("PasswordReset");
            var payload = protector.Unprotect(token).Split('|');
            if (payload.Length != 3) return false;
            if (!Guid.TryParse(payload[0], out userId)) return false;
            email = payload[1];
            if (!long.TryParse(payload[2], out var ticks)) return false;
            return new DateTime(ticks, DateTimeKind.Utc) >= DateTime.UtcNow;
        }
        catch
        {
            return false;
        }
    }
}
