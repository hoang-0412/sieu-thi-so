using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api")]
public class ProductsApiController : ControllerBase
{
    private readonly CatalogService _catalogService;
    private readonly VoucherService _voucherService;
    private readonly ShippingCalculator _shippingCalculator;

    public ProductsApiController(
        CatalogService catalogService,
        VoucherService voucherService,
        ShippingCalculator shippingCalculator)
    {
        _catalogService = catalogService;
        _voucherService = voucherService;
        _shippingCalculator = shippingCalculator;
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

    [HttpGet("brands")]
    public async Task<IActionResult> GetBrands()
    {
        var brands = await _catalogService.GetActiveBrandsAsync();
        return Ok(brands);
    }

    [HttpGet("vouchers/active")]
    public async Task<IActionResult> GetActiveVouchers()
    {
        var vouchers = await _voucherService.GetActivePublicVouchersAsync();
        return Ok(vouchers);
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("vouchers/apply")]
    public async Task<IActionResult> ApplyVoucher([FromBody] ApiApplyVoucherRequest request)
    {
        var userId = this.GetUserId()!.Value;
        var (_, fee) = _shippingCalculator.Calculate(request.Province, 500);
        var res = await _voucherService.ValidateAndComputeAsync(request.VoucherCode, userId, request.SubTotal, fee);
        if (!res.Success) return BadRequest(new { message = res.Message });

        return Ok(new
        {
            res.Message,
            code = res.Data.Voucher.Code,
            discountAmount = res.Data.DiscountAmount,
            shippingFee = fee
        });
    }
}
