using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class CartService
{
    public const string CartSessionCookieName = "sts_cart_sid";
    private readonly EcommerceDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CartService(EcommerceDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public string GetOrCreateGuestSessionId()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null) return Guid.NewGuid().ToString("N");

        if (context.Request.Cookies.TryGetValue(CartSessionCookieName, out var existing) && !string.IsNullOrWhiteSpace(existing))
            return existing;

        var sid = Guid.NewGuid().ToString("N");
        context.Response.Cookies.Append(CartSessionCookieName, sid, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(30)
        });
        return sid;
    }

    public async Task<Cart> GetOrCreateCartAsync(Guid? userId)
    {
        Cart? cart = null;
        if (userId.HasValue)
        {
            cart = await _db.Carts
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value);

            if (cart is null)
            {
                cart = new Cart
                {
                    Id = Guid.NewGuid(),
                    UserId = userId.Value,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _db.Carts.Add(cart);
                await _db.SaveChangesAsync();
            }
            return cart;
        }

        var sid = GetOrCreateGuestSessionId();
        cart = await _db.Carts
            .Include(c => c.CartItems)
            .FirstOrDefaultAsync(c => c.SessionId == sid);

        if (cart is null)
        {
            cart = new Cart
            {
                Id = Guid.NewGuid(),
                SessionId = sid,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Carts.Add(cart);
            await _db.SaveChangesAsync();
        }
        return cart;
    }

    public async Task<CartViewModel> GetCartViewModelAsync(Guid? userId)
    {
        Cart? cart = null;
        if (userId.HasValue)
        {
            cart = await LoadCartQuery().FirstOrDefaultAsync(c => c.UserId == userId.Value);
        }
        else if (_httpContextAccessor.HttpContext?.Request.Cookies.TryGetValue(CartSessionCookieName, out var sid) == true &&
                 !string.IsNullOrWhiteSpace(sid))
        {
            cart = await LoadCartQuery().FirstOrDefaultAsync(c => c.SessionId == sid);
        }

        if (cart is null) return new CartViewModel();

        var items = new List<CartItemViewModel>();
        foreach (var ci in cart.CartItems.OrderByDescending(i => i.AddedAt))
        {
            var v = ci.Variant;
            var p = v.Product;
            var available = v.InventoryItem is null ? 0 : Math.Max(0, v.InventoryItem.QuantityOnHand - v.InventoryItem.QuantityReserved);
            var isProductActive = p.Status == (byte)ProductStatus.Active && v.IsActive;
            var isOrderable = isProductActive && available >= ci.Quantity;

            string? warning = null;
            if (!isProductActive) warning = "Sản phẩm đã ngừng bán.";
            else if (available <= 0) warning = "Sản phẩm tạm hết hàng.";
            else if (ci.Quantity > available) warning = $"Chỉ còn {available} sản phẩm khả dụng.";

            var img = p.ProductImages
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.DisplayOrder)
                .Select(i => i.ImageUrl)
                .FirstOrDefault() ?? "/images/products/default.svg";

            items.Add(new CartItemViewModel
            {
                CartItemId = ci.Id,
                VariantId = v.Id,
                ProductId = p.Id,
                ProductName = p.Name,
                ProductSlug = p.Slug,
                Sku = v.Sku,
                VariantInfo = string.Join(" / ", new[] { v.Size, v.Color }.Where(s => !string.IsNullOrWhiteSpace(s))),
                ImageUrl = img,
                UnitPrice = v.Price,
                WeightGram = v.WeightGram,
                Quantity = ci.Quantity,
                AvailableStock = available,
                IsOrderable = isOrderable,
                WarningMessage = warning
            });
        }

        return new CartViewModel
        {
            CartId = cart.Id,
            Items = items
        };
    }

    public async Task<int> GetCartItemCountAsync(Guid? userId)
    {
        if (userId.HasValue)
        {
            return await _db.CartItems
                .Where(ci => ci.Cart.UserId == userId.Value)
                .SumAsync(ci => (int?)ci.Quantity) ?? 0;
        }

        if (_httpContextAccessor.HttpContext?.Request.Cookies.TryGetValue(CartSessionCookieName, out var sid) == true &&
            !string.IsNullOrWhiteSpace(sid))
        {
            return await _db.CartItems
                .Where(ci => ci.Cart.SessionId == sid)
                .SumAsync(ci => (int?)ci.Quantity) ?? 0;
        }
        return 0;
    }

    public async Task<ServiceResult<int>> AddToCartAsync(Guid? userId, Guid variantId, int quantity)
    {
        if (quantity <= 0) return ServiceResult<int>.Fail("Số lượng phải lớn hơn 0.");

        var variant = await _db.ProductVariants
            .Include(v => v.Product)
            .Include(v => v.InventoryItem)
            .FirstOrDefaultAsync(v => v.Id == variantId);

        if (variant is null || !variant.IsActive || variant.Product.Status != (byte)ProductStatus.Active)
        {
            return ServiceResult<int>.Fail("Sản phẩm không tồn tại hoặc đã ngừng bán.");
        }

        var available = variant.InventoryItem is null
            ? 0
            : Math.Max(0, variant.InventoryItem.QuantityOnHand - variant.InventoryItem.QuantityReserved);

        var cart = await GetOrCreateCartAsync(userId);
        var existing = await _db.CartItems.FirstOrDefaultAsync(ci => ci.CartId == cart.Id && ci.VariantId == variantId);
        var newQty = (existing?.Quantity ?? 0) + quantity;

        if (newQty > available)
        {
            return ServiceResult<int>.Fail($"Số lượng vượt tồn kho khả dụng (còn {available} sản phẩm).");
        }

        if (existing is null)
        {
            _db.CartItems.Add(new CartItem
            {
                Id = Guid.NewGuid(),
                CartId = cart.Id,
                VariantId = variantId,
                Quantity = quantity,
                AddedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.Quantity = newQty;
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var totalCount = await _db.CartItems.Where(ci => ci.CartId == cart.Id).SumAsync(ci => ci.Quantity);
        return ServiceResult<int>.Ok(totalCount, $"Đã thêm {variant.Product.Name} vào giỏ hàng.");
    }

    public async Task<ServiceResult> UpdateQuantityAsync(Guid? userId, Guid cartItemId, int quantity)
    {
        var cart = await GetOrCreateCartAsync(userId);
        var item = await _db.CartItems
            .Include(ci => ci.Variant).ThenInclude(v => v.InventoryItem)
            .Include(ci => ci.Variant).ThenInclude(v => v.Product)
            .FirstOrDefaultAsync(ci => ci.Id == cartItemId && ci.CartId == cart.Id);

        if (item is null) return ServiceResult.Fail("Không tìm thấy sản phẩm trong giỏ.");

        if (quantity <= 0)
        {
            _db.CartItems.Remove(item);
            cart.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return ServiceResult.Ok("Đã xóa sản phẩm khỏi giỏ hàng.");
        }

        if (item.Variant.Product.Status != (byte)ProductStatus.Active || !item.Variant.IsActive)
        {
            return ServiceResult.Fail("Sản phẩm đã ngừng bán.");
        }

        var available = item.Variant.InventoryItem is null
            ? 0
            : Math.Max(0, item.Variant.InventoryItem.QuantityOnHand - item.Variant.InventoryItem.QuantityReserved);

        if (quantity > available)
        {
            return ServiceResult.Fail($"Số lượng vượt tồn kho khả dụng (còn {available}).");
        }

        item.Quantity = quantity;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã cập nhật số lượng.");
    }

    public async Task<ServiceResult> RemoveItemAsync(Guid? userId, Guid cartItemId)
    {
        var cart = await GetOrCreateCartAsync(userId);
        var item = await _db.CartItems.FirstOrDefaultAsync(ci => ci.Id == cartItemId && ci.CartId == cart.Id);
        if (item is null) return ServiceResult.Fail("Không tìm thấy sản phẩm trong giỏ.");

        _db.CartItems.Remove(item);
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok("Đã xóa khỏi giỏ hàng.");
    }

    public async Task<ServiceResult> ClearCartAsync(Guid? userId)
    {
        var cart = await GetOrCreateCartAsync(userId);
        if (cart.CartItems.Count > 0)
        {
            _db.CartItems.RemoveRange(cart.CartItems);
            cart.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
        return ServiceResult.Ok("Đã xóa toàn bộ sản phẩm khỏi giỏ hàng.");
    }

    public async Task MergeGuestCartToUserAsync(Guid userId)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null) return;
        if (!context.Request.Cookies.TryGetValue(CartSessionCookieName, out var sid) || string.IsNullOrWhiteSpace(sid))
            return;

        var guestCart = await _db.Carts
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Variant)
                    .ThenInclude(v => v.InventoryItem)
            .FirstOrDefaultAsync(c => c.SessionId == sid);

        if (guestCart is null || guestCart.CartItems.Count == 0)
        {
            if (guestCart is not null)
            {
                _db.Carts.Remove(guestCart);
                await _db.SaveChangesAsync();
            }
            context.Response.Cookies.Delete(CartSessionCookieName);
            return;
        }

        var userCart = await GetOrCreateCartAsync(userId);
        var userItems = await _db.CartItems.Where(ci => ci.CartId == userCart.Id).ToListAsync();

        foreach (var gItem in guestCart.CartItems)
        {
            var available = gItem.Variant.InventoryItem is null
                ? 0
                : Math.Max(0, gItem.Variant.InventoryItem.QuantityOnHand - gItem.Variant.InventoryItem.QuantityReserved);
            if (available <= 0) continue;

            var existing = userItems.FirstOrDefault(ui => ui.VariantId == gItem.VariantId);
            if (existing is null)
            {
                _db.CartItems.Add(new CartItem
                {
                    Id = Guid.NewGuid(),
                    CartId = userCart.Id,
                    VariantId = gItem.VariantId,
                    Quantity = Math.Min(gItem.Quantity, available),
                    AddedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Quantity = Math.Min(existing.Quantity + gItem.Quantity, available);
            }
        }

        userCart.UpdatedAt = DateTime.UtcNow;
        _db.Carts.Remove(guestCart);
        await _db.SaveChangesAsync();
        context.Response.Cookies.Delete(CartSessionCookieName);
    }

    private IQueryable<Cart> LoadCartQuery() =>
        _db.Carts
            .AsNoTracking()
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Variant)
                    .ThenInclude(v => v.Product)
                        .ThenInclude(p => p.ProductImages)
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Variant)
                    .ThenInclude(v => v.InventoryItem);
}
