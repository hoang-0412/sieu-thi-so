using System.Diagnostics;
using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ECommerce.Services;

public class CatalogService
{
    private const string CacheVersionKey = "catalog_version_token";
    private readonly EcommerceDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly AuditService _auditService;

    public CatalogService(EcommerceDbContext db, IMemoryCache cache, AuditService auditService)
    {
        _db = db;
        _cache = cache;
        _auditService = auditService;
    }

    private string GetCacheVersion() =>
        _cache.GetOrCreate(CacheVersionKey, entry =>
        {
            entry.Priority = CacheItemPriority.NeverRemove;
            return Guid.NewGuid().ToString("N");
        })!;

    public void InvalidateCatalogCache()
    {
        _cache.Set(CacheVersionKey, Guid.NewGuid().ToString("N"),
            new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });
    }

    public async Task<List<CategoryNodeViewModel>> GetCategoryTreeAsync()
    {
        var ver = GetCacheVersion();
        return (await _cache.GetOrCreateAsync($"cat_tree_{ver}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var all = await _db.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();

            var lookup = all.ToDictionary(
                c => c.Id,
                c => new CategoryNodeViewModel
                {
                    Id = c.Id,
                    ParentId = c.ParentId,
                    Name = c.Name,
                    Slug = c.Slug,
                    DisplayOrder = c.DisplayOrder,
                    IsActive = c.IsActive
                });

            var roots = new List<CategoryNodeViewModel>();
            foreach (var node in lookup.Values)
            {
                if (node.ParentId.HasValue && lookup.TryGetValue(node.ParentId.Value, out var parent))
                    parent.Children.Add(node);
                else
                    roots.Add(node);
            }
            return roots;
        }))!;
    }

    public async Task<List<Brand>> GetActiveBrandsAsync()
    {
        var ver = GetCacheVersion();
        return (await _cache.GetOrCreateAsync($"brands_{ver}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await _db.Brands.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync();
        }))!;
    }

    public async Task<HomeIndexViewModel> GetHomeDataAsync()
    {
        var ver = GetCacheVersion();
        var categories = await GetCategoryTreeAsync();
        var brands = await GetActiveBrandsAsync();

        var featured = await _cache.GetOrCreateAsync($"home_featured_{ver}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await QueryProductCards((byte)ProductStatus.Active)
                .OrderByDescending(p => p.CreatedAt)
                .Take(8)
                .Select(p => MapToCard(p))
                .ToListAsync();
        }) ?? [];

        var bestSellers = await _cache.GetOrCreateAsync($"home_bestsellers_{ver}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await QueryProductCards((byte)ProductStatus.Active)
                .OrderByDescending(p => p.ProductVariants.SelectMany(v => v.OrderItems).Sum(oi => (int?)oi.Quantity) ?? 0)
                .ThenByDescending(p => p.CreatedAt)
                .Take(4)
                .Select(p => MapToCard(p))
                .ToListAsync();
        }) ?? [];

        var now = DateTime.UtcNow;
        var vouchers = await _db.Vouchers
            .AsNoTracking()
            .Where(v => v.IsActive && v.StartDate <= now && v.EndDate >= now && (!v.MaxTotalUses.HasValue || v.CurrentUses < v.MaxTotalUses.Value))
            .OrderBy(v => v.MinOrderValue)
            .Take(4)
            .ToListAsync();

        return new HomeIndexViewModel
        {
            Categories = categories,
            Brands = brands,
            FeaturedProducts = featured,
            BestSellers = bestSellers,
            ActiveVouchers = vouchers
        };
    }

    public async Task<ProductSearchResultViewModel> SearchProductsAsync(ProductFilterViewModel filter)
    {
        var sw = Stopwatch.StartNew();
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 48);

        var ver = GetCacheVersion();
        var cacheKey = $"search_{ver}_{filter.Q}_{filter.Category}_{filter.BrandId}_{filter.MinPrice}_{filter.MaxPrice}_{filter.Sort}_{filter.Page}_{filter.PageSize}";

        var cached = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(3);

            // Only Active products appear in storefront search
            var query = QueryProductCards((byte)ProductStatus.Active);

            if (!string.IsNullOrWhiteSpace(filter.Q))
            {
                var q = filter.Q.Trim();
                query = query.Where(p =>
                    p.Name.Contains(q) ||
                    (p.Description != null && p.Description.Contains(q)) ||
                    p.ProductVariants.Any(v => v.Sku.Contains(q)));
            }

            if (!string.IsNullOrWhiteSpace(filter.Category))
            {
                var catIds = await ResolveCategoryAndDescendantIdsAsync(filter.Category.Trim());
                if (catIds.Count > 0)
                    query = query.Where(p => p.Categories.Any(c => catIds.Contains(c.Id)));
                else
                    query = query.Where(p => false);
            }

            if (filter.BrandId.HasValue)
            {
                query = query.Where(p => p.BrandId == filter.BrandId.Value);
            }

            if (filter.MinPrice.HasValue)
            {
                query = query.Where(p => p.ProductVariants.Any(v => v.IsActive && v.Price >= filter.MinPrice.Value));
            }

            if (filter.MaxPrice.HasValue)
            {
                query = query.Where(p => p.ProductVariants.Any(v => v.IsActive && v.Price <= filter.MaxPrice.Value));
            }

            var totalCount = await query.CountAsync();

            IOrderedQueryable<Product> ordered = filter.Sort switch
            {
                "price_asc" => query.OrderBy(p => p.ProductVariants.Where(v => v.IsActive).Min(v => (decimal?)v.Price) ?? 0m),
                "price_desc" => query.OrderByDescending(p => p.ProductVariants.Where(v => v.IsActive).Min(v => (decimal?)v.Price) ?? 0m),
                "bestselling" => query.OrderByDescending(p => p.ProductVariants.SelectMany(v => v.OrderItems).Sum(oi => (int?)oi.Quantity) ?? 0),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };

            var items = await ordered
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(p => MapToCard(p))
                .ToListAsync();

            return (items, totalCount);
        });

        sw.Stop();
        return new ProductSearchResultViewModel
        {
            Filter = filter,
            Items = cached.items,
            TotalCount = cached.totalCount,
            Categories = await GetCategoryTreeAsync(),
            Brands = await GetActiveBrandsAsync(),
            ElapsedMs = sw.ElapsedMilliseconds
        };
    }

    public async Task<ProductDetailViewModel?> GetProductBySlugAsync(string slug)
    {
        // Only Active products are visible on storefront
        var product = await _db.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Categories)
            .Include(p => p.ProductImages)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.InventoryItem)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == (byte)ProductStatus.Active);

        if (product is null) return null;

        var catIds = product.Categories.Select(c => c.Id).ToList();
        var related = await QueryProductCards((byte)ProductStatus.Active)
            .Where(p => p.Id != product.Id && (p.BrandId == product.BrandId || p.Categories.Any(c => catIds.Contains(c.Id))))
            .OrderByDescending(p => p.CreatedAt)
            .Take(4)
            .Select(p => MapToCard(p))
            .ToListAsync();

        return new ProductDetailViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Slug = product.Slug,
            Description = product.Description,
            BrandName = product.Brand?.Name,
            Status = product.Status,
            CategoryNames = product.Categories.Select(c => c.Name).ToList(),
            Images = product.ProductImages
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.DisplayOrder)
                .Select(i => i.ImageUrl)
                .DefaultIfEmpty("/images/products/default.svg")
                .ToList(),
            ImageItems = product.ProductImages
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.DisplayOrder)
                .Select(i => new ProductImageItemVm
                {
                    Id = i.Id,
                    ImageUrl = i.ImageUrl,
                    IsPrimary = i.IsPrimary,
                    VariantId = i.VariantId
                })
                .ToList(),
            Variants = product.ProductVariants
                .Where(v => v.IsActive)
                .OrderBy(v => v.Price)
                .Select(v => new ProductVariantOptionViewModel
                {
                    Id = v.Id,
                    Sku = v.Sku,
                    Size = v.Size,
                    Color = v.Color,
                    Price = v.Price,
                    WeightGram = v.WeightGram,
                    AvailableStock = v.InventoryItem is null ? 0 : Math.Max(0, v.InventoryItem.QuantityOnHand - v.InventoryItem.QuantityReserved),
                    MinStockThreshold = v.InventoryItem?.MinStockThreshold ?? 5,
                    IsActive = v.IsActive
                })
                .ToList(),
            RelatedProducts = related
        };
    }

    public async Task<List<Product>> GetAdminProductsAsync(string? q = null, byte? status = null)
    {
        var query = _db.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Categories)
            .Include(p => p.ProductImages)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.InventoryItem)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.ProductVariants.Any(v => v.Sku.Contains(term)));
        }

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        return await query.OrderByDescending(p => p.CreatedAt).ToListAsync();
    }

    public async Task<Product?> GetProductByIdForAdminAsync(Guid id) =>
        await _db.Products
            .Include(p => p.Brand)
            .Include(p => p.Categories)
            .Include(p => p.ProductImages)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.InventoryItem)
            .FirstOrDefaultAsync(p => p.Id == id);

    public async Task<ServiceResult<Guid>> SaveProductAsync(Guid actorUserId, AdminProductFormViewModel model)
    {
        var slug = string.IsNullOrWhiteSpace(model.Slug) ? Slugify(model.Name) : Slugify(model.Slug);

        if (model.Id.HasValue)
        {
            var product = await _db.Products
                .Include(p => p.Categories)
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == model.Id.Value);

            if (product is null) return ServiceResult<Guid>.Fail("Không tìm thấy sản phẩm.");

            var slugExists = await _db.Products.AnyAsync(p => p.Slug == slug && p.Id != product.Id);
            if (slugExists) slug = $"{slug}-{Guid.NewGuid().ToString("N")[..4]}";

            var oldStatus = product.Status;
            product.Name = model.Name.Trim();
            product.Slug = slug;
            product.BrandId = model.BrandId;
            product.Description = model.Description?.Trim();
            product.Status = (byte)model.Status;
            product.UpdatedAt = DateTime.UtcNow;

            product.Categories.Clear();
            if (model.SelectedCategoryIds.Count > 0)
            {
                var cats = await _db.Categories.Where(c => model.SelectedCategoryIds.Contains(c.Id)).ToListAsync();
                foreach (var c in cats) product.Categories.Add(c);
            }

            if (!string.IsNullOrWhiteSpace(model.ImageUrl))
            {
                var primary = product.ProductImages.FirstOrDefault(i => i.IsPrimary);
                if (primary is not null)
                    primary.ImageUrl = model.ImageUrl.Trim();
                else
                    _db.ProductImages.Add(new ProductImage
                    {
                        Id = Guid.NewGuid(),
                        ProductId = product.Id,
                        ImageUrl = model.ImageUrl.Trim(),
                        IsPrimary = true,
                        DisplayOrder = 1
                    });
            }

            if (oldStatus != product.Status)
            {
                _auditService.AddLog(actorUserId, "ChangeProductStatus", "Product", product.Id.ToString(),
                    new { Status = oldStatus }, new { Status = product.Status });
            }

            await _db.SaveChangesAsync();
            InvalidateCatalogCache();
            return ServiceResult<Guid>.Ok(product.Id, "Đã cập nhật sản phẩm.");
        }
        else
        {
            if (await _db.Products.AnyAsync(p => p.Slug == slug))
                slug = $"{slug}-{Guid.NewGuid().ToString("N")[..4]}";

            var sku = string.IsNullOrWhiteSpace(model.InitialSku)
                ? $"SKU-{Guid.NewGuid().ToString("N")[..6].ToUpper()}"
                : model.InitialSku.Trim().ToUpperInvariant();

            if (await _db.ProductVariants.AnyAsync(v => v.Sku == sku))
                return ServiceResult<Guid>.Fail($"Mã SKU {sku} đã tồn tại.");

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = model.Name.Trim(),
                Slug = slug,
                BrandId = model.BrandId,
                Description = model.Description?.Trim(),
                Status = (byte)model.Status,
                CreatedAt = DateTime.UtcNow
            };

            if (model.SelectedCategoryIds.Count > 0)
            {
                var cats = await _db.Categories.Where(c => model.SelectedCategoryIds.Contains(c.Id)).ToListAsync();
                foreach (var c in cats) product.Categories.Add(c);
            }

            var variantId = Guid.NewGuid();
            var variant = new ProductVariant
            {
                Id = variantId,
                ProductId = product.Id,
                Sku = sku,
                Size = string.IsNullOrWhiteSpace(model.InitialSize) ? "Tiêu chuẩn" : model.InitialSize.Trim(),
                Color = string.IsNullOrWhiteSpace(model.InitialColor) ? "Mặc định" : model.InitialColor.Trim(),
                Price = model.InitialPrice,
                WeightGram = model.InitialWeightGram,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var inv = new InventoryItem
            {
                VariantId = variantId,
                QuantityOnHand = Math.Max(0, model.InitialStock),
                QuantityReserved = 0,
                MinStockThreshold = 5,
                UpdatedAt = DateTime.UtcNow
            };

            _db.Products.Add(product);
            _db.ProductVariants.Add(variant);
            _db.InventoryItems.Add(inv);
            _db.ProductImages.Add(new ProductImage
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                ImageUrl = string.IsNullOrWhiteSpace(model.ImageUrl) ? "/images/products/default.svg" : model.ImageUrl.Trim(),
                IsPrimary = true,
                DisplayOrder = 1
            });

            if (model.InitialStock > 0)
            {
                _db.StockMovements.Add(new StockMovement
                {
                    VariantId = variantId,
                    MovementType = (byte)StockMovementType.StockIn,
                    QuantityChange = model.InitialStock,
                    Note = "Tồn kho khởi tạo khi tạo sản phẩm",
                    CreatedByUserId = actorUserId,
                    CreatedAt = DateTime.UtcNow
                });
            }

            _auditService.AddLog(actorUserId, "CreateProduct", "Product", product.Id.ToString(),
                null, new { product.Name, product.Slug, sku, model.InitialPrice });

            await _db.SaveChangesAsync();
            InvalidateCatalogCache();
            return ServiceResult<Guid>.Ok(product.Id, "Đã tạo sản phẩm mới.");
        }
    }

    public async Task<ServiceResult> AddVariantAsync(Guid actorUserId, AdminVariantCreateViewModel model)
    {
        var sku = model.Sku.Trim().ToUpperInvariant();
        if (await _db.ProductVariants.AnyAsync(v => v.Sku == sku))
            return ServiceResult.Fail($"SKU {sku} đã tồn tại.");

        var variantId = Guid.NewGuid();
        _db.ProductVariants.Add(new ProductVariant
        {
            Id = variantId,
            ProductId = model.ProductId,
            Sku = sku,
            Size = model.Size?.Trim(),
            Color = model.Color?.Trim(),
            Price = model.Price,
            WeightGram = model.WeightGram,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });

        _db.InventoryItems.Add(new InventoryItem
        {
            VariantId = variantId,
            QuantityOnHand = Math.Max(0, model.InitialStock),
            QuantityReserved = 0,
            MinStockThreshold = 5,
            UpdatedAt = DateTime.UtcNow
        });

        if (model.InitialStock > 0)
        {
            _db.StockMovements.Add(new StockMovement
            {
                VariantId = variantId,
                MovementType = (byte)StockMovementType.StockIn,
                QuantityChange = model.InitialStock,
                Note = "Tồn kho khởi tạo biến thể mới",
                CreatedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã thêm biến thể {sku}.");
    }

    public async Task<ServiceResult> UpdateVariantPriceAsync(Guid actorUserId, Guid variantId, decimal newPrice, bool isActive)
    {
        if (newPrice < 0) return ServiceResult.Fail("Giá bán không được âm.");

        var variant = await _db.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId);
        if (variant is null) return ServiceResult.Fail("Không tìm thấy biến thể.");

        var oldPrice = variant.Price;
        var oldActive = variant.IsActive;
        variant.Price = newPrice;
        variant.IsActive = isActive;
        variant.UpdatedAt = DateTime.UtcNow;

        // Price changes are logged while existing orders keep snapshot UnitPrice
        _auditService.AddLog(actorUserId, "UpdatePrice", "ProductVariant", variant.Id.ToString(),
            new { variant.Sku, Price = oldPrice, IsActive = oldActive },
            new { variant.Sku, Price = newPrice, IsActive = isActive });

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã cập nhật giá SKU {variant.Sku} thành {newPrice:N0}₫ (không ảnh hưởng đơn cũ).");
    }

    public async Task<ServiceResult> UpdateVariantAsync(Guid actorUserId, AdminVariantUpdateViewModel model)
    {
        if (model.Price < 0) return ServiceResult.Fail("Giá bán không được âm.");
        var variant = await _db.ProductVariants.FirstOrDefaultAsync(v => v.Id == model.VariantId && v.ProductId == model.ProductId);
        if (variant is null) return ServiceResult.Fail("Không tìm thấy biến thể.");

        var sku = model.Sku.Trim().ToUpperInvariant();
        if (await _db.ProductVariants.AnyAsync(v => v.Sku == sku && v.Id != variant.Id))
            return ServiceResult.Fail($"Mã SKU {sku} đã tồn tại.");

        var oldPrice = variant.Price;
        var oldSku = variant.Sku;
        variant.Sku = sku;
        variant.Size = model.Size?.Trim();
        variant.Color = model.Color?.Trim();
        variant.Price = model.Price;
        variant.WeightGram = model.WeightGram;
        variant.IsActive = model.IsActive;
        variant.UpdatedAt = DateTime.UtcNow;

        if (oldPrice != model.Price)
        {
            _auditService.AddLog(actorUserId, "UpdatePrice", "ProductVariant", variant.Id.ToString(),
                new { Sku = oldSku, Price = oldPrice }, new { Sku = sku, Price = model.Price });
        }

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã cập nhật phiên bản {sku}.");
    }

    public async Task<ServiceResult> ChangeProductStatusAsync(Guid actorUserId, Guid productId, ProductStatus status)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null) return ServiceResult.Fail("Không tìm thấy sản phẩm.");

        var oldStatus = product.Status;
        product.Status = (byte)status;
        product.UpdatedAt = DateTime.UtcNow;

        if (oldStatus != product.Status)
        {
            _auditService.AddLog(actorUserId, "ChangeProductStatus", "Product", product.Id.ToString(),
                new { Status = oldStatus }, new { Status = product.Status });
        }

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã chuyển trạng thái sản phẩm sang {status.ToVietnamese()}.");
    }

    public async Task<ServiceResult> AddProductImageAsync(Guid productId, string imageUrl, Guid? variantId, bool isPrimary)
    {
        var product = await _db.Products.Include(p => p.ProductImages).FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null) return ServiceResult.Fail("Không tìm thấy sản phẩm.");

        var makePrimary = isPrimary || product.ProductImages.Count == 0;
        if (makePrimary)
        {
            foreach (var img in product.ProductImages) img.IsPrimary = false;
        }

        _db.ProductImages.Add(new ProductImage
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            VariantId = variantId,
            ImageUrl = imageUrl.Trim(),
            IsPrimary = makePrimary,
            DisplayOrder = product.ProductImages.Count + 1
        });

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok("Đã thêm ảnh sản phẩm.");
    }

    public async Task<ServiceResult> SetPrimaryImageAsync(Guid productId, Guid imageId)
    {
        var images = await _db.ProductImages.Where(i => i.ProductId == productId).ToListAsync();
        var target = images.FirstOrDefault(i => i.Id == imageId);
        if (target is null) return ServiceResult.Fail("Không tìm thấy ảnh.");

        foreach (var img in images) img.IsPrimary = img.Id == imageId;
        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok("Đã đặt làm ảnh đại diện.");
    }

    public async Task<ServiceResult> DeleteProductImageAsync(Guid productId, Guid imageId)
    {
        var images = await _db.ProductImages.Where(i => i.ProductId == productId).OrderBy(i => i.DisplayOrder).ToListAsync();
        var target = images.FirstOrDefault(i => i.Id == imageId);
        if (target is null) return ServiceResult.Fail("Không tìm thấy ảnh.");

        var wasPrimary = target.IsPrimary;
        _db.ProductImages.Remove(target);
        if (wasPrimary)
        {
            var next = images.FirstOrDefault(i => i.Id != imageId);
            if (next is not null) next.IsPrimary = true;
        }

        await _db.SaveChangesAsync();
        InvalidateCatalogCache();
        return ServiceResult.Ok("Đã xóa ảnh sản phẩm.");
    }

    private IQueryable<Product> QueryProductCards(byte status) =>
        _db.Products
            .AsNoTracking()
            .Where(p => p.Status == status && p.ProductVariants.Any(v => v.IsActive));

    private static ProductCardViewModel MapToCard(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Slug = p.Slug,
        BrandName = p.Brand != null ? p.Brand.Name : null,
        BrandSlug = p.Brand != null ? p.Brand.Slug : null,
        ImageUrl = p.ProductImages
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .Select(i => i.ImageUrl)
            .FirstOrDefault() ?? "/images/products/default.svg",
        MinPrice = p.ProductVariants.Where(v => v.IsActive).Min(v => (decimal?)v.Price) ?? 0m,
        MaxPrice = p.ProductVariants.Where(v => v.IsActive).Max(v => (decimal?)v.Price) ?? 0m,
        TotalAvailable = p.ProductVariants
            .Where(v => v.IsActive && v.InventoryItem != null)
            .Sum(v => v.InventoryItem!.QuantityOnHand - v.InventoryItem.QuantityReserved),
        DefaultVariantId = p.ProductVariants
            .Where(v => v.IsActive)
            .OrderBy(v => v.Price)
            .Select(v => (Guid?)v.Id)
            .FirstOrDefault(),
        DefaultSku = p.ProductVariants
            .Where(v => v.IsActive)
            .OrderBy(v => v.Price)
            .Select(v => v.Sku)
            .FirstOrDefault(),
        CategoryNames = p.Categories.Select(c => c.Name).ToList(),
        Status = p.Status
    };

    private async Task<List<int>> ResolveCategoryAndDescendantIdsAsync(string slug)
    {
        var all = await _db.Categories.AsNoTracking().Where(c => c.IsActive).ToListAsync();
        var root = all.FirstOrDefault(c => c.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));
        if (root is null) return [];

        var result = new List<int> { root.Id };
        var queue = new Queue<int>();
        queue.Enqueue(root.Id);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var child in all.Where(c => c.ParentId == current))
            {
                result.Add(child.Id);
                queue.Enqueue(child.Id);
            }
        }
        return result;
    }

    public static string Slugify(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "san-pham";
        var normalized = input.Trim().ToLowerInvariant()
            .Replace("đ", "d")
            .Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        var prevDash = false;
        foreach (var ch in normalized)
        {
            var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                prevDash = false;
            }
            else if (!prevDash && sb.Length > 0)
            {
                sb.Append('-');
                prevDash = true;
            }
        }
        return sb.ToString().Trim('-');
    }
}
