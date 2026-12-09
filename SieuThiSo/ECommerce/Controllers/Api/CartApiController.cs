using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/cart")]
public class CartApiController : ControllerBase
{
    private readonly CartService _cartService;

    public CartApiController(CartService cartService)
    {
        _cartService = cartService;
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpGet]
    public async Task<IActionResult> GetCart()
    {
        var cart = await _cartService.GetCartViewModelAsync(this.GetUserId());
        return Ok(cart);
    }

    [HttpGet("guest")]
    public async Task<IActionResult> GetGuestCart()
    {
        var cart = await _cartService.GetCartViewModelAsync(null);
        return Ok(cart);
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("items")]
    public async Task<IActionResult> AddToCart([FromBody] ApiCartItemRequest request)
    {
        var res = await _cartService.AddToCartAsync(this.GetUserId(), request.VariantId, request.Quantity);
        if (!res.Success) return BadRequest(new { message = res.Message });
        return Ok(new { message = res.Message, totalQuantity = res.Data });
    }

    [HttpPost("guest/items")]
    public async Task<IActionResult> AddToGuestCart([FromBody] ApiCartItemRequest request)
    {
        var res = await _cartService.AddToCartAsync(null, request.VariantId, request.Quantity);
        if (!res.Success) return BadRequest(new { message = res.Message });
        return Ok(new { message = res.Message, totalQuantity = res.Data });
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPut("items/{cartItemId:guid}")]
    public async Task<IActionResult> UpdateCartItem(Guid cartItemId, [FromBody] ApiUpdateCartQtyRequest request)
        => this.ToApiResponse(await _cartService.UpdateQuantityAsync(this.GetUserId(), cartItemId, request.Quantity));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpDelete("items/{cartItemId:guid}")]
    public async Task<IActionResult> RemoveCartItem(Guid cartItemId)
        => this.ToApiResponse(await _cartService.RemoveItemAsync(this.GetUserId(), cartItemId));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpDelete]
    public async Task<IActionResult> ClearCart()
        => this.ToApiResponse(await _cartService.ClearCartAsync(this.GetUserId()));
}
