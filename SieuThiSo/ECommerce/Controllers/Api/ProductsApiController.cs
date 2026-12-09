using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api")]
public class ProductsApiController : ControllerBase
{
    private readonly CatalogService _catalogService;

    public ProductsApiController(CatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    [HttpGet("products")]
    public async Task<IActionResult> GetProducts([FromQuery] ProductFilterViewModel filter)
    {
        var result = await _catalogService.SearchProductsAsync(filter);
        return Ok(new
        {
            result.TotalCount,
            result.TotalPages,
            result.ElapsedMs,
            result.Filter.Page,
            result.Filter.PageSize,
            result.Items
        });
    }

    [HttpGet("products/{slug}")]
    public async Task<IActionResult> GetProduct(string slug)
    {
        var product = await _catalogService.GetProductBySlugAsync(slug);
        if (product is null) return NotFound(new { message = "Không tìm thấy sản phẩm hoặc đã ngừng bán." });
        return Ok(product);
    }

    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories()
    {
        var tree = await _catalogService.GetCategoryTreeAsync();
        return Ok(tree);
    }
}
