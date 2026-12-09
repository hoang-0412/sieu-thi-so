using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/admin")]
[Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName, Roles = RoleNames.Admin)]
public class AdminCatalogApiController : ControllerBase
{
    private readonly CatalogService _catalogService;
    private readonly CatalogMetaService _metaService;

    public AdminCatalogApiController(CatalogService catalogService, CatalogMetaService metaService)
    {
        _catalogService = catalogService;
        _metaService = metaService;
    }

    [HttpPost("products")]
    public async Task<IActionResult> CreateProduct([FromBody] AdminProductFormViewModel model)
    {
        model.Id = null;
        var res = await _catalogService.SaveProductAsync(this.GetUserId()!.Value, model);
        if (!res.Success) return BadRequest(new { message = res.Message });
        return Ok(new { message = res.Message, productId = res.Data });
    }

    [HttpPut("products/{id:guid}")]
    public async Task<IActionResult> UpdateProduct(Guid id, [FromBody] AdminProductFormViewModel model)
    {
        model.Id = id;
        var res = await _catalogService.SaveProductAsync(this.GetUserId()!.Value, model);
        if (!res.Success) return BadRequest(new { message = res.Message });
        return Ok(new { message = res.Message, productId = res.Data });
    }

    [HttpPost("products/{id:guid}/variants")]
    public async Task<IActionResult> AddVariant(Guid id, [FromBody] AdminVariantCreateViewModel model)
    {
        model.ProductId = id;
        return this.ToApiResponse(await _catalogService.AddVariantAsync(this.GetUserId()!.Value, model));
    }

    [HttpPut("variants/{variantId:guid}/price")]
    public async Task<IActionResult> UpdateVariantPrice(Guid variantId, [FromBody] ApiUpdatePriceRequest request)
        => this.ToApiResponse(await _catalogService.UpdateVariantPriceAsync(this.GetUserId()!.Value, variantId, request.Price, request.IsActive));

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory([FromBody] CategoryFormViewModel model)
    {
        model.Id = null;
        return this.ToApiResponse(await _metaService.SaveCategoryAsync(this.GetUserId()!.Value, model));
    }

    [HttpPut("categories/{id:int}")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] CategoryFormViewModel model)
    {
        model.Id = id;
        return this.ToApiResponse(await _metaService.SaveCategoryAsync(this.GetUserId()!.Value, model));
    }

    [HttpPost("brands")]
    public async Task<IActionResult> CreateBrand([FromBody] BrandFormViewModel model)
    {
        model.Id = null;
        return this.ToApiResponse(await _metaService.SaveBrandAsync(this.GetUserId()!.Value, model));
    }

    [HttpPut("brands/{id:int}")]
    public async Task<IActionResult> UpdateBrand(int id, [FromBody] BrandFormViewModel model)
    {
        model.Id = id;
        return this.ToApiResponse(await _metaService.SaveBrandAsync(this.GetUserId()!.Value, model));
    }
}
