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

    public async Task<InventoryPageViewModel> GetInventoryPageAsync(bool onlyLowStock = false, string? q = null, byte? movementType = null)
    {
        var query = _db.InventoryItems
            .AsNoTracking()
            .Include(i => i.Variant).ThenInclude(v => v.Product)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(i => i.Variant.Product.Name.Contains(term) || i.Variant.Sku.Contains(term));
        }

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

        var movQuery = _db.StockMovements
            .AsNoTracking()
            .Include(m => m.Variant).ThenInclude(v => v.Product)
            .Include(m => m.CreatedByUser)
            .Include(m => m.ReferenceOrder)
            .AsQueryable();

        if (movementType.HasValue)
            movQuery = movQuery.Where(m => m.MovementType == movementType.Value);

        var movements = await movQuery
            .OrderByDescending(m => m.CreatedAt)
            .Take(60)
            .ToListAsync();

        var activeReservations = await _db.StockReservations
            .AsNoTracking()
            .Include(r => r.Order)
            .Include(r => r.Variant).ThenInclude(v => v.Product)
            .Where(r => r.Status == (byte)ReservationStatus.Active)
            .OrderBy(r => r.ExpiresAt)
            .Take(40)
            .ToListAsync();

        return new InventoryPageViewModel
        {
            Items = items,
            RecentMovements = movements,
            ActiveReservations = activeReservations,
            OnlyLowStock = onlyLowStock,
            Q = q,
            MovementTypeFilter = movementType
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

    public async Task<ServiceResult> CreateBatchStockReceiptAsync(Guid actorUserId, List<StockReceiptBatchLineViewModel> lines, string? supplierNote)
    {
        var grouped = lines
            .Where(l => l.VariantId != Guid.Empty && l.Quantity > 0)
            .GroupBy(l => l.VariantId)
            .Select(g => (VariantId: g.Key, Quantity: g.Sum(x => x.Quantity)))
            .ToList();

        if (grouped.Count == 0)
            return ServiceResult.Fail("Vui lòng chọn ít nhất một mặt hàng với số lượng lớn hơn 0.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var ids = grouped.Select(g => g.VariantId).ToList();
        var inventories = await _db.InventoryItems
            .Include(i => i.Variant)
            .Where(i => ids.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId);

        var now = DateTime.UtcNow;
        var note = string.IsNullOrWhiteSpace(supplierNote) ? "Phiếu nhập kho tổng hợp" : supplierNote.Trim();

        foreach (var (variantId, qty) in grouped)
        {
            if (!inventories.TryGetValue(variantId, out var inv))
                return ServiceResult.Fail("Có mặt hàng không tồn tại trong kho.");

            var oldOnHand = inv.QuantityOnHand;
            inv.QuantityOnHand += qty;
            inv.UpdatedAt = now;

            _db.StockMovements.Add(new StockMovement
            {
                VariantId = variantId,
                MovementType = (byte)StockMovementType.StockIn,
                QuantityChange = qty,
                Note = note,
                CreatedByUserId = actorUserId,
                CreatedAt = now
            });

            _auditService.AddLog(actorUserId, "CreateStockReceipt", "InventoryItem", variantId.ToString(),
                new { inv.Variant.Sku, QuantityOnHand = oldOnHand },
                new { inv.Variant.Sku, QuantityOnHand = inv.QuantityOnHand, Added = qty, Note = note });
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        _catalogService.InvalidateCatalogCache();

        return ServiceResult.Ok($"Đã lập phiếu nhập kho thành công cho {grouped.Count} mặt hàng (+{grouped.Sum(g => g.Quantity)} sản phẩm).");
    }
}
