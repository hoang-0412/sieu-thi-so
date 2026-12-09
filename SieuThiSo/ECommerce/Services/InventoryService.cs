using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class InventoryService
{
    private readonly EcommerceDbContext _db;
    private readonly CatalogService _catalogService;
    private readonly AuditService _auditService;

    public InventoryService(EcommerceDbContext db, CatalogService catalogService, AuditService auditService)
    {
        _db = db;
        _catalogService = catalogService;
        _auditService = auditService;
    }

    public async Task<InventoryPageViewModel> GetInventoryPageAsync(bool onlyLowStock = false)
    {
        var query = _db.InventoryItems
            .AsNoTracking()
            .Include(i => i.Variant).ThenInclude(v => v.Product)
            .AsQueryable();

        if (onlyLowStock)
        {
            query = query.Where(i => (i.QuantityOnHand - i.QuantityReserved) <= i.MinStockThreshold);
        }

        var items = await query
            .OrderBy(i => i.QuantityOnHand - i.QuantityReserved)
            .Select(i => new LowStockItemViewModel
            {
                VariantId = i.VariantId,
                ProductName = i.Variant.Product.Name,
                Sku = i.Variant.Sku,
                VariantInfo = (i.Variant.Size ?? "") + (i.Variant.Color != null ? " / " + i.Variant.Color : ""),
                QuantityOnHand = i.QuantityOnHand,
                QuantityReserved = i.QuantityReserved,
                QuantityAvailable = i.QuantityOnHand - i.QuantityReserved,
                MinStockThreshold = i.MinStockThreshold
            })
            .ToListAsync();

        var movements = await _db.StockMovements
            .AsNoTracking()
            .Include(m => m.Variant).ThenInclude(v => v.Product)
            .Include(m => m.CreatedByUser)
            .Include(m => m.ReferenceOrder)
            .OrderByDescending(m => m.CreatedAt)
            .Take(40)
            .ToListAsync();

        return new InventoryPageViewModel
        {
            Items = items,
            RecentMovements = movements,
            OnlyLowStock = onlyLowStock
        };
    }

    public async Task<List<LowStockItemViewModel>> ListLowStockItemsAsync()
    {
        return await _db.InventoryItems
            .AsNoTracking()
            .Include(i => i.Variant).ThenInclude(v => v.Product)
            .Where(i => (i.QuantityOnHand - i.QuantityReserved) <= i.MinStockThreshold)
            .OrderBy(i => i.QuantityOnHand - i.QuantityReserved)
            .Select(i => new LowStockItemViewModel
            {
                VariantId = i.VariantId,
                ProductName = i.Variant.Product.Name,
                Sku = i.Variant.Sku,
                VariantInfo = (i.Variant.Size ?? "") + (i.Variant.Color != null ? " / " + i.Variant.Color : ""),
                QuantityOnHand = i.QuantityOnHand,
                QuantityReserved = i.QuantityReserved,
                QuantityAvailable = i.QuantityOnHand - i.QuantityReserved,
                MinStockThreshold = i.MinStockThreshold
            })
            .ToListAsync();
    }

    public async Task<ServiceResult> CreateStockReceiptAsync(Guid actorUserId, Guid variantId, int quantity, string? note)
    {
        if (quantity <= 0) return ServiceResult.Fail("Số lượng nhập kho phải lớn hơn 0.");

        var inv = await _db.InventoryItems.Include(i => i.Variant).FirstOrDefaultAsync(i => i.VariantId == variantId);
        if (inv is null) return ServiceResult.Fail("Không tìm thấy mặt hàng trong kho.");

        var oldOnHand = inv.QuantityOnHand;
        inv.QuantityOnHand += quantity;
        inv.UpdatedAt = DateTime.UtcNow;

        _db.StockMovements.Add(new StockMovement
        {
            VariantId = variantId,
            MovementType = (byte)StockMovementType.StockIn,
            QuantityChange = quantity,
            Note = string.IsNullOrWhiteSpace(note) ? "Phiếu nhập kho" : note.Trim(),
            CreatedByUserId = actorUserId,
            CreatedAt = DateTime.UtcNow
        });

        _auditService.AddLog(actorUserId, "CreateStockReceipt", "InventoryItem", variantId.ToString(),
            new { inv.Variant.Sku, QuantityOnHand = oldOnHand },
            new { inv.Variant.Sku, QuantityOnHand = inv.QuantityOnHand, Added = quantity });

        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã nhập +{quantity} cho SKU {inv.Variant.Sku}.");
    }

    public async Task<ServiceResult> AdjustStockAsync(Guid actorUserId, Guid variantId, int newQuantityOnHand, int minThreshold, string reason)
    {
        if (newQuantityOnHand < 0) return ServiceResult.Fail("Tồn kho thực tế không thể âm.");

        var inv = await _db.InventoryItems.Include(i => i.Variant).FirstOrDefaultAsync(i => i.VariantId == variantId);
        if (inv is null) return ServiceResult.Fail("Không tìm thấy mặt hàng trong kho.");

        if (newQuantityOnHand < inv.QuantityReserved)
        {
            return ServiceResult.Fail($"Không thể điều chỉnh thấp hơn số lượng đang giữ cho đơn ({inv.QuantityReserved}).");
        }

        var diff = newQuantityOnHand - inv.QuantityOnHand;
        var oldVal = new { inv.QuantityOnHand, inv.MinStockThreshold };

        inv.QuantityOnHand = newQuantityOnHand;
        inv.MinStockThreshold = Math.Max(0, minThreshold);
        inv.UpdatedAt = DateTime.UtcNow;

        _db.StockMovements.Add(new StockMovement
        {
            VariantId = variantId,
            MovementType = (byte)StockMovementType.Adjustment,
            QuantityChange = diff,
            Note = string.IsNullOrWhiteSpace(reason) ? "Kiểm kê và điều chỉnh tồn kho" : reason.Trim(),
            CreatedByUserId = actorUserId,
            CreatedAt = DateTime.UtcNow
        });

        _auditService.AddLog(actorUserId, "AdjustStock", "InventoryItem", variantId.ToString(),
            oldVal, new { inv.QuantityOnHand, inv.MinStockThreshold, Reason = reason });

        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã điều chỉnh tồn kho SKU {inv.Variant.Sku} thành {newQuantityOnHand}.");
    }
}
