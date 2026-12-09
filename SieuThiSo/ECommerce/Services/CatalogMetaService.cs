using ECommerce.Models;
using ECommerce.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class CatalogMetaService
{
    private readonly EcommerceDbContext _db;
    private readonly CatalogService _catalogService;
    private readonly AuditService _auditService;

    public CatalogMetaService(EcommerceDbContext db, CatalogService catalogService, AuditService auditService)
    {
        _db = db;
        _catalogService = catalogService;
        _auditService = auditService;
    }

    public async Task<List<Category>> GetAllCategoriesFlatAsync() =>
        await _db.Categories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();

    public async Task<List<Brand>> GetAllBrandsAsync() =>
        await _db.Brands.AsNoTracking().OrderBy(b => b.Name).ToListAsync();

    public async Task<CatalogMetaPageViewModel> GetCatalogMetaPageAsync()
    {
        var categories = await GetAllCategoriesFlatAsync();
        var brands = await GetAllBrandsAsync();
        var catCounts = await _db.Categories.AsNoTracking().Select(c => new { c.Id, Count = c.Products.Count }).ToDictionaryAsync(x => x.Id, x => x.Count);
        var brandCounts = await _db.Brands.AsNoTracking().Select(b => new { b.Id, Count = b.Products.Count }).ToDictionaryAsync(x => x.Id, x => x.Count);

        return new CatalogMetaPageViewModel
        {
            Categories = categories,
            Brands = brands,
            CategoryProductCounts = catCounts,
            BrandProductCounts = brandCounts
        };
    }

    public async Task<ServiceResult> SaveCategoryAsync(Guid actorUserId, CategoryFormViewModel model)
    {
        var name = model.Name.Trim();
        var slug = string.IsNullOrWhiteSpace(model.Slug) ? CatalogService.Slugify(name) : CatalogService.Slugify(model.Slug);

        if (model.Id.HasValue)
        {
            var cat = await _db.Categories.FirstOrDefaultAsync(c => c.Id == model.Id.Value);
            if (cat is null) return ServiceResult.Fail("Không tìm thấy danh mục.");
            if (model.ParentId == cat.Id) return ServiceResult.Fail("Danh mục cha không thể là chính nó.");

            if (await _db.Categories.AnyAsync(c => c.Slug == slug && c.Id != cat.Id))
                slug = $"{slug}-{cat.Id}";

            cat.Name = name;
            cat.Slug = slug;
            cat.ParentId = model.ParentId;
            cat.DisplayOrder = model.DisplayOrder;
            cat.IsActive = model.IsActive;

            _auditService.AddLog(actorUserId, "UpdateCategory", "Category", cat.Id.ToString(), null, new { cat.Name, cat.Slug, cat.IsActive });
            await _db.SaveChangesAsync();
            _catalogService.InvalidateCatalogCache();
            return ServiceResult.Ok($"Đã cập nhật danh mục {cat.Name}.");
        }

        if (await _db.Categories.AnyAsync(c => c.Slug == slug))
            slug = $"{slug}-{Guid.NewGuid().ToString("N")[..4]}";

        var created = new Category
        {
            Name = name,
            Slug = slug,
            ParentId = model.ParentId,
            DisplayOrder = model.DisplayOrder,
            IsActive = true
        };
        _db.Categories.Add(created);
        await _db.SaveChangesAsync();

        if (!model.IsActive)
        {
            created.IsActive = false;
            await _db.SaveChangesAsync();
        }

        _auditService.AddLog(actorUserId, "CreateCategory", "Category", created.Id.ToString(), null, new { created.Name, created.Slug });
        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã thêm danh mục {created.Name}.");
    }

    public async Task<ServiceResult> DeleteCategoryAsync(Guid actorUserId, int categoryId)
    {
        var cat = await _db.Categories
            .Include(c => c.InverseParent)
            .Include(c => c.Products)
            .FirstOrDefaultAsync(c => c.Id == categoryId);
        if (cat is null) return ServiceResult.Fail("Không tìm thấy danh mục.");

        if (cat.InverseParent.Count > 0 || cat.Products.Count > 0)
            return ServiceResult.Fail("Không thể xóa danh mục đang có danh mục con hoặc sản phẩm. Hãy chuyển sang trạng thái ẩn.");

        _db.Categories.Remove(cat);
        _auditService.AddLog(actorUserId, "DeleteCategory", "Category", categoryId.ToString(), new { cat.Name }, null);
        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã xóa danh mục {cat.Name}.");
    }

    public async Task<ServiceResult> SaveBrandAsync(Guid actorUserId, BrandFormViewModel model, string? uploadedLogoUrl = null)
    {
        var name = model.Name.Trim();
        var slug = string.IsNullOrWhiteSpace(model.Slug) ? CatalogService.Slugify(name) : CatalogService.Slugify(model.Slug);
        var logo = !string.IsNullOrWhiteSpace(uploadedLogoUrl) ? uploadedLogoUrl : model.LogoUrl?.Trim();

        if (model.Id.HasValue)
        {
            var brand = await _db.Brands.FirstOrDefaultAsync(b => b.Id == model.Id.Value);
            if (brand is null) return ServiceResult.Fail("Không tìm thấy thương hiệu.");

            if (await _db.Brands.AnyAsync(b => (b.Name == name || b.Slug == slug) && b.Id != brand.Id))
                return ServiceResult.Fail("Tên hoặc đường dẫn thương hiệu đã tồn tại.");

            brand.Name = name;
            brand.Slug = slug;
            if (!string.IsNullOrWhiteSpace(logo)) brand.LogoUrl = logo;
            brand.IsActive = model.IsActive;

            _auditService.AddLog(actorUserId, "UpdateBrand", "Brand", brand.Id.ToString(), null, new { brand.Name, brand.IsActive });
            await _db.SaveChangesAsync();
            _catalogService.InvalidateCatalogCache();
            return ServiceResult.Ok($"Đã cập nhật thương hiệu {brand.Name}.");
        }

        if (await _db.Brands.AnyAsync(b => b.Name == name || b.Slug == slug))
            return ServiceResult.Fail("Tên hoặc đường dẫn thương hiệu đã tồn tại.");

        var created = new Brand
        {
            Name = name,
            Slug = slug,
            LogoUrl = logo,
            IsActive = true
        };
        _db.Brands.Add(created);
        await _db.SaveChangesAsync();

        if (!model.IsActive)
        {
            created.IsActive = false;
            await _db.SaveChangesAsync();
        }

        _auditService.AddLog(actorUserId, "CreateBrand", "Brand", created.Id.ToString(), null, new { created.Name });
        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã thêm thương hiệu {created.Name}.");
    }

    public async Task<ServiceResult> DeleteBrandAsync(Guid actorUserId, int brandId)
    {
        var brand = await _db.Brands.Include(b => b.Products).FirstOrDefaultAsync(b => b.Id == brandId);
        if (brand is null) return ServiceResult.Fail("Không tìm thấy thương hiệu.");
        if (brand.Products.Count > 0)
            return ServiceResult.Fail("Không thể xóa thương hiệu đang có sản phẩm. Hãy chuyển sang trạng thái ẩn.");

        _db.Brands.Remove(brand);
        _auditService.AddLog(actorUserId, "DeleteBrand", "Brand", brandId.ToString(), new { brand.Name }, null);
        await _db.SaveChangesAsync();
        _catalogService.InvalidateCatalogCache();
        return ServiceResult.Ok($"Đã xóa thương hiệu {brand.Name}.");
    }
}
