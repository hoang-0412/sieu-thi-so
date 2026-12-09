using ECommerce.Services;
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

    public async Task<IActionResult> Index(bool onlyLowStock = false)
    {
        var model = await _inventoryService.GetInventoryPageAsync(onlyLowStock);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StockIn(Guid variantId, int quantity, string? note)
    {
        var res = await _inventoryService.CreateStockReceiptAsync(this.GetUserId()!.Value, variantId, quantity, note);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(Guid variantId, int newQuantityOnHand, int minThreshold, string reason)
    {
        var res = await _inventoryService.AdjustStockAsync(this.GetUserId()!.Value, variantId, newQuantityOnHand, minThreshold, reason);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
