using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class VoucherService
{
    private readonly EcommerceDbContext _db;
    private readonly AuditService _auditService;

    public VoucherService(EcommerceDbContext db, AuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    public async Task<ServiceResult<(Voucher Voucher, decimal DiscountAmount)>> ValidateAndComputeAsync(
        string? code, Guid userId, decimal subTotal, decimal shippingFee)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return ServiceResult<(Voucher, decimal)>.Fail("Chưa nhập mã giảm giá.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.Code.ToUpper() == normalized);
        if (voucher is null || !voucher.IsActive)
        {
            return ServiceResult<(Voucher, decimal)>.Fail("Mã giảm giá không tồn tại hoặc đã ngừng áp dụng.");
        }

        var now = DateTime.UtcNow;
        if (now < voucher.StartDate || now > voucher.EndDate)
        {
            return ServiceResult<(Voucher, decimal)>.Fail("Mã giảm giá chưa đến hạn hoặc đã hết hạn sử dụng.");
        }

        if (subTotal < voucher.MinOrderValue)
        {
            return ServiceResult<(Voucher, decimal)>.Fail($"Đơn hàng tối thiểu {voucher.MinOrderValue:N0}₫ để áp dụng mã {voucher.Code}.");
        }

        if (voucher.MaxTotalUses.HasValue && voucher.CurrentUses >= voucher.MaxTotalUses.Value)
        {
            return ServiceResult<(Voucher, decimal)>.Fail($"Mã {voucher.Code} đã hết lượt sử dụng.");
        }

        var userUses = await _db.VoucherUsages.CountAsync(u => u.VoucherId == voucher.Id && u.UserId == userId);
        if (userUses >= voucher.MaxUsesPerUser)
        {
            return ServiceResult<(Voucher, decimal)>.Fail($"Bạn đã sử dụng tối đa {voucher.MaxUsesPerUser} lần cho mã {voucher.Code}.");
        }

        var discount = CalculateDiscount(voucher, subTotal, shippingFee);
        return ServiceResult<(Voucher, decimal)>.Ok((voucher, discount), $"Đã áp dụng mã {voucher.Code} (-{discount:N0}₫).");
    }

    public static decimal CalculateDiscount(Voucher voucher, decimal subTotal, decimal shippingFee)
    {
        decimal raw = (VoucherDiscountType)voucher.DiscountType switch
        {
            VoucherDiscountType.Percentage => Math.Round(subTotal * voucher.DiscountValue / 100m, 0, MidpointRounding.AwayFromZero),
            VoucherDiscountType.FixedAmount => voucher.DiscountValue,
            VoucherDiscountType.FreeShipping => shippingFee,
            _ => 0m
        };

        if (voucher.MaxDiscountAmount.HasValue && raw > voucher.MaxDiscountAmount.Value)
        {
            raw = voucher.MaxDiscountAmount.Value;
        }

        // BR-04: Discount cannot make total < 0
        var maxAllowed = subTotal + shippingFee;
        return Math.Clamp(raw, 0m, maxAllowed);
    }

    public async Task<List<Voucher>> GetActivePublicVouchersAsync()
    {
        var now = DateTime.UtcNow;
        return await _db.Vouchers
            .AsNoTracking()
            .Where(v => v.IsActive && v.StartDate <= now && v.EndDate >= now && (!v.MaxTotalUses.HasValue || v.CurrentUses < v.MaxTotalUses.Value))
            .OrderBy(v => v.MinOrderValue)
            .ToListAsync();
    }

    public async Task<List<Voucher>> GetAllAsync() =>
        await _db.Vouchers.AsNoTracking().OrderByDescending(v => v.CreatedAt).ToListAsync();

    public async Task<ServiceResult> CreateVoucherAsync(Guid actorUserId, AdminVoucherFormViewModel model)
    {
        var code = model.Code.Trim().ToUpperInvariant();
        if (await _db.Vouchers.AnyAsync(v => v.Code.ToUpper() == code))
        {
            return ServiceResult.Fail($"Mã {code} đã tồn tại.");
        }

        if (model.EndDate <= model.StartDate)
        {
            return ServiceResult.Fail("Ngày kết thúc phải lớn hơn ngày bắt đầu.");
        }

        var voucher = new Voucher
        {
            Id = Guid.NewGuid(),
            Code = code,
            DiscountType = (byte)model.DiscountType,
            DiscountValue = model.DiscountType == VoucherDiscountType.FreeShipping ? 0 : model.DiscountValue,
            MaxDiscountAmount = model.MaxDiscountAmount,
            MinOrderValue = model.MinOrderValue,
            StartDate = model.StartDate.ToUniversalTime(),
            EndDate = model.EndDate.ToUniversalTime(),
            MaxTotalUses = model.MaxTotalUses,
            CurrentUses = 0,
            MaxUsesPerUser = model.MaxUsesPerUser,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.Vouchers.Add(voucher);
        _auditService.AddLog(actorUserId, "CreateVoucher", "Voucher", voucher.Id.ToString(),
            null, new { voucher.Code, voucher.DiscountType, voucher.DiscountValue, voucher.MinOrderValue });
        await _db.SaveChangesAsync();

        if (!model.IsActive)
        {
            voucher.IsActive = false;
            await _db.SaveChangesAsync();
        }

        return ServiceResult.Ok($"Đã tạo mã giảm giá {voucher.Code}.");
    }

    public async Task<ServiceResult> ToggleActiveAsync(Guid actorUserId, Guid voucherId)
    {
        var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.Id == voucherId);
        if (voucher is null) return ServiceResult.Fail("Không tìm thấy mã giảm giá.");

        var oldState = voucher.IsActive;
        voucher.IsActive = !voucher.IsActive;
        _auditService.AddLog(actorUserId, "ToggleVoucher", "Voucher", voucher.Id.ToString(),
            new { IsActive = oldState }, new { voucher.IsActive });
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(voucher.IsActive ? $"Đã kích hoạt mã {voucher.Code}." : $"Đã tạm ngừng mã {voucher.Code}.");
    }
}
