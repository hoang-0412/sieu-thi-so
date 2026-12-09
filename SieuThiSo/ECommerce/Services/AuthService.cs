using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class AuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly EcommerceDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;
    private readonly TokenProtectionService _tokenService;
    private readonly AuditService _auditService;

    public AuthService(
        EcommerceDbContext db,
        PasswordHasher<User> passwordHasher,
        TokenProtectionService tokenService,
        AuditService auditService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _auditService = auditService;
    }

    public async Task<ServiceResult<(User User, string ConfirmToken)>> RegisterAsync(RegisterViewModel model)
    {
        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
        {
            return ServiceResult<(User, string)>.Fail("Email đã được sử dụng.");
        }

        if (!string.IsNullOrWhiteSpace(model.PhoneNumber))
        {
            var phone = model.PhoneNumber.Trim();
            if (await _db.Users.AnyAsync(u => u.PhoneNumber == phone))
            {
                return ServiceResult<(User, string)>.Fail("Số điện thoại đã được đăng ký.");
            }
        }

        var customerRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == RoleNames.Customer);
        if (customerRole is null)
        {
            customerRole = new Role { Name = RoleNames.Customer, Description = "Khách hàng đã đăng ký" };
            _db.Roles.Add(customerRole);
            await _db.SaveChangesAsync();
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim(),
            FullName = model.FullName.Trim(),
            IsEmailConfirmed = false,
            AccessFailedCount = 0,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);
        user.Roles.Add(customerRole);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var token = _tokenService.CreateEmailConfirmationToken(user.Id, user.Email);
        return ServiceResult<(User, string)>.Ok((user, token), "Đăng ký tài khoản thành công.");
    }

    public async Task<ServiceResult<User>> LoginAsync(string identifier, string password)
    {
        var key = identifier.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == key || u.PhoneNumber == identifier.Trim());

        if (user is null)
        {
            return ServiceResult<User>.Fail("Tài khoản hoặc mật khẩu không chính xác.");
        }

        if (!user.IsActive)
        {
            return ServiceResult<User>.Fail("Tài khoản đã bị vô hiệu hóa.");
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            var remain = Math.Ceiling((user.LockoutEnd.Value - DateTimeOffset.UtcNow).TotalMinutes);
            return ServiceResult<User>.Fail($"Tài khoản tạm khóa do nhập sai nhiều lần. Vui lòng thử lại sau {remain} phút.");
        }

        var verify = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verify == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount++;
            if (user.AccessFailedCount >= MaxFailedAttempts)
            {
                user.LockoutEnd = DateTimeOffset.UtcNow.Add(LockoutDuration);
                _auditService.AddLog(user.Id, "AccountLockout", "User", user.Id.ToString(),
                    null, new { user.Email, user.AccessFailedCount, user.LockoutEnd });
                await _db.SaveChangesAsync();
                return ServiceResult<User>.Fail("Bạn đã nhập sai quá 5 lần. Tài khoản bị khóa 15 phút.");
            }

            await _db.SaveChangesAsync();
            return ServiceResult<User>.Fail($"Tài khoản hoặc mật khẩu không chính xác (còn {MaxFailedAttempts - user.AccessFailedCount} lần thử).");
        }

        if (verify == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
        }

        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult<User>.Ok(user, "Đăng nhập thành công.");
    }

    public async Task<ServiceResult> ConfirmEmailAsync(string token)
    {
        if (!_tokenService.TryValidateEmailConfirmationToken(token, out var userId, out var email))
        {
            return ServiceResult.Fail("Liên kết xác thực email không hợp lệ hoặc đã hết hạn.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Email == email);
        if (user is null) return ServiceResult.Fail("Không tìm thấy tài khoản.");

        user.IsEmailConfirmed = true;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Xác thực email thành công!");
    }

    public async Task<ServiceResult<string>> CreatePasswordResetTokenAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalized && u.IsActive);
        if (user is null)
        {
            return ServiceResult<string>.Fail("Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu đã được tạo.");
        }

        var token = _tokenService.CreatePasswordResetToken(user.Id, user.Email);
        return ServiceResult<string>.Ok(token, "Đã tạo liên kết đặt lại mật khẩu.");
    }

    public async Task<ServiceResult> ResetPasswordAsync(string token, string newPassword)
    {
        if (!_tokenService.TryValidatePasswordResetToken(token, out var userId, out var email))
        {
            return ServiceResult.Fail("Token đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Email == email);
        if (user is null) return ServiceResult.Fail("Không tìm thấy tài khoản.");

        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đặt lại mật khẩu thành công. Vui lòng đăng nhập.");
    }

    public async Task<ServiceResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return ServiceResult.Fail("Không tìm thấy người dùng.");

        if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword) == PasswordVerificationResult.Failed)
        {
            return ServiceResult.Fail("Mật khẩu hiện tại không đúng.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đổi mật khẩu thành công.");
    }

    public async Task<ProfileViewModel?> GetProfileAsync(Guid userId)
    {
        var user = await _db.Users
            .Include(u => u.Roles)
            .Include(u => u.Addresses)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null) return null;

        return new ProfileViewModel
        {
            UserId = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            IsEmailConfirmed = user.IsEmailConfirmed,
            Roles = user.Roles.Select(r => r.Name).ToList(),
            Addresses = user.Addresses.OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedAt).ToList()
        };
    }

    public async Task<ServiceResult> SaveAddressAsync(Guid userId, AddressFormViewModel model)
    {
        var existingCount = await _db.Addresses.CountAsync(a => a.UserId == userId);
        var shouldBeDefault = model.IsDefault || existingCount == 0;

        if (shouldBeDefault)
        {
            var others = await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault).ToListAsync();
            foreach (var item in others) item.IsDefault = false;
        }

        if (model.Id.HasValue)
        {
            var addr = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == model.Id.Value && a.UserId == userId);
            if (addr is null) return ServiceResult.Fail("Không tìm thấy địa chỉ.");
            addr.RecipientName = model.RecipientName.Trim();
            addr.PhoneNumber = model.PhoneNumber.Trim();
            addr.Province = model.Province.Trim();
            addr.District = model.District.Trim();
            addr.Ward = model.Ward.Trim();
            addr.StreetAddress = model.StreetAddress.Trim();
            addr.IsDefault = shouldBeDefault;
        }
        else
        {
            _db.Addresses.Add(new Address
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RecipientName = model.RecipientName.Trim(),
                PhoneNumber = model.PhoneNumber.Trim(),
                Province = model.Province.Trim(),
                District = model.District.Trim(),
                Ward = model.Ward.Trim(),
                StreetAddress = model.StreetAddress.Trim(),
                IsDefault = shouldBeDefault,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã lưu địa chỉ giao hàng.");
    }

    public async Task<ServiceResult> SetDefaultAddressAsync(Guid userId, Guid addressId)
    {
        var addresses = await _db.Addresses.Where(a => a.UserId == userId).ToListAsync();
        var target = addresses.FirstOrDefault(a => a.Id == addressId);
        if (target is null) return ServiceResult.Fail("Không tìm thấy địa chỉ.");

        foreach (var addr in addresses) addr.IsDefault = addr.Id == addressId;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã đặt làm địa chỉ mặc định.");
    }

    public async Task<ServiceResult> DeleteAddressAsync(Guid userId, Guid addressId)
    {
        var addr = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
        if (addr is null) return ServiceResult.Fail("Không tìm thấy địa chỉ.");

        _db.Addresses.Remove(addr);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã xóa địa chỉ.");
    }

    public async Task<ServiceResult> AssignRoleAsync(Guid actorUserId, Guid targetUserId, string roleName, bool grant)
    {
        var user = await _db.Users.Include(u => u.Roles).FirstOrDefaultAsync(u => u.Id == targetUserId);
        if (user is null) return ServiceResult.Fail("Không tìm thấy người dùng.");

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == roleName);
        if (role is null) return ServiceResult.Fail("Vai trò không hợp lệ.");

        var oldRoles = user.Roles.Select(r => r.Name).ToList();

        if (grant)
        {
            if (user.Roles.All(r => r.Id != role.Id))
                user.Roles.Add(role);
        }
        else
        {
            if (user.Roles.Count <= 1 && user.Roles.Any(r => r.Id == role.Id))
                return ServiceResult.Fail("Người dùng phải có ít nhất một vai trò.");

            var existing = user.Roles.FirstOrDefault(r => r.Id == role.Id);
            if (existing is not null) user.Roles.Remove(existing);
        }

        var newRoles = user.Roles.Select(r => r.Name).ToList();
        _auditService.AddLog(actorUserId, "AssignRole", "User", user.Id.ToString(),
            new { Roles = oldRoles }, new { Roles = newRoles });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã cập nhật phân quyền người dùng.");
    }

    public async Task<ServiceResult> UpdateProfileAsync(Guid userId, UpdateProfileViewModel model)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return ServiceResult.Fail("Không tìm thấy người dùng.");

        var phone = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        if (phone is not null && await _db.Users.AnyAsync(u => u.PhoneNumber == phone && u.Id != userId))
        {
            return ServiceResult.Fail("Số điện thoại đã được sử dụng bởi tài khoản khác.");
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = phone;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã cập nhật thông tin cá nhân.");
    }

    public async Task<ServiceResult<string>> CreateEmailConfirmationTokenForUserAsync(Guid userId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return ServiceResult<string>.Fail("Không tìm thấy người dùng.");
        if (user.IsEmailConfirmed) return ServiceResult<string>.Fail("Email đã được xác thực.");

        var token = _tokenService.CreateEmailConfirmationToken(user.Id, user.Email);
        return ServiceResult<string>.Ok(token, "Đã tạo liên kết xác thực email.");
    }

    public async Task<ServiceResult<User>> CreateUserByAdminAsync(Guid actorUserId, AdminCreateUserViewModel model)
    {
        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
            return ServiceResult<User>.Fail("Email đã tồn tại.");

        var phone = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        if (phone is not null && await _db.Users.AnyAsync(u => u.PhoneNumber == phone))
            return ServiceResult<User>.Fail("Số điện thoại đã tồn tại.");

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == model.RoleName);
        if (role is null) return ServiceResult<User>.Fail("Vai trò không hợp lệ.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            PhoneNumber = phone,
            FullName = model.FullName.Trim(),
            IsEmailConfirmed = true,
            AccessFailedCount = 0,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);
        user.Roles.Add(role);

        _db.Users.Add(user);
        _auditService.AddLog(actorUserId, "CreateUser", "User", user.Id.ToString(),
            null, new { user.Email, user.FullName, Role = role.Name });
        await _db.SaveChangesAsync();

        return ServiceResult<User>.Ok(user, $"Đã tạo tài khoản {user.Email}.");
    }

    public async Task<ServiceResult> SetUserActiveAndUnlockAsync(Guid actorUserId, Guid targetUserId, bool isActive, bool unlockLockout)
    {
        if (actorUserId == targetUserId && !isActive)
            return ServiceResult.Fail("Không thể tự khóa tài khoản đang đăng nhập.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId);
        if (user is null) return ServiceResult.Fail("Không tìm thấy người dùng.");

        var oldState = new { user.IsActive, user.LockoutEnd, user.AccessFailedCount };
        user.IsActive = isActive;
        if (unlockLockout)
        {
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
        }
        user.UpdatedAt = DateTime.UtcNow;

        _auditService.AddLog(actorUserId, isActive ? "UnlockUser" : "LockUser", "User", user.Id.ToString(),
            oldState, new { user.IsActive, user.LockoutEnd, user.AccessFailedCount });
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isActive ? $"Đã mở khóa tài khoản {user.Email}." : $"Đã tạm khóa tài khoản {user.Email}.");
    }

    public async Task<List<Address>> GetAddressesAsync(Guid userId) =>
        await _db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .ToListAsync();

    public async Task<List<User>> SearchUsersAsync(string? q = null, string? role = null)
    {
        var query = _db.Users
            .AsNoTracking()
            .Include(u => u.Roles)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u =>
                u.FullName.Contains(term) ||
                u.Email.Contains(term) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(u => u.Roles.Any(r => r.Name == role));
        }

        return await query.OrderByDescending(u => u.CreatedAt).ToListAsync();
    }

    public async Task<List<Role>> GetAllRolesAsync() =>
        await _db.Roles.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
}
