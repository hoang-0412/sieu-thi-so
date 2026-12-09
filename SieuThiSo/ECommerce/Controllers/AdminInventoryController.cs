using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "WarehouseOrAdmin")]
public class AdminInventoryController : Controller
{
    private readonly InventoryService _inventoryService;

    public AdminInventoryController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    public async Task<IActionResult> Index(bool onlyLowStock = false, string? q = null, byte? movementType = null) =>
        View(await _inventoryService.GetInventoryPageAsync(onlyLowStock, q, movementType));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StockIn(Guid variantId, int quantity, string? note)
    {
        this.SetFlash(await _inventoryService.CreateStockReceiptAsync(this.GetUserId()!.Value, variantId, quantity, note));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BatchStockIn(StockReceiptBatchViewModel model)
    {
        var lines = model.VariantIds
            .Zip(model.Quantities, (vid, qty) => new StockReceiptBatchLineViewModel { VariantId = vid, Quantity = qty })
            .ToList();

        this.SetFlash(await _inventoryService.CreateBatchStockReceiptAsync(this.GetUserId()!.Value, lines, model.SupplierNote));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(Guid variantId, int newQuantityOnHand, int minThreshold, string reason)
    {
        this.SetFlash(await _inventoryService.AdjustStockAsync(this.GetUserId()!.Value, variantId, newQuantityOnHand, minThreshold, reason));
        return RedirectToAction(nameof(Index));
    }
}
