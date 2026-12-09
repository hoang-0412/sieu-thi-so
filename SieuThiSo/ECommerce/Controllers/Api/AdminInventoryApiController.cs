using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/admin/inventory")]
[Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = $"{RoleNames.Admin},{RoleNames.Warehouse}")]
public class AdminInventoryApiController : ControllerBase
{
    private readonly InventoryService _inventoryService;

    public AdminInventoryApiController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    [HttpGet]
    public async Task<IActionResult> GetInventory([FromQuery] bool onlyLowStock = false, [FromQuery] string? q = null)
    {
        var page = await _inventoryService.GetInventoryPageAsync(onlyLowStock, q);
        return Ok(new
        {
            page.Items,
            Movements = page.RecentMovements.Select(m => new { m.Id, m.Variant.Sku, m.MovementType, m.QuantityChange, m.Note, m.CreatedAt })
        });
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStock() => Ok(await _inventoryService.ListLowStockItemsAsync());

    [HttpPost("receipts")]
    public async Task<IActionResult> CreateStockReceipt([FromBody] ApiStockReceiptRequest request)
        => this.ToApiResponse(await _inventoryService.CreateStockReceiptAsync(this.GetUserId()!.Value, request.VariantId, request.Quantity, request.Note));

    [HttpPost("adjust")]
    public async Task<IActionResult> AdjustStock([FromBody] ApiStockAdjustRequest request)
        => this.ToApiResponse(await _inventoryService.AdjustStockAsync(this.GetUserId()!.Value, request.VariantId, request.NewQuantityOnHand, request.MinThreshold, request.Reason));
}
