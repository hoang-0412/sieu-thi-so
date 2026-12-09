using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AdminCatalogMetaController : Controller
{
    private readonly CatalogMetaService _metaService;
    private readonly IWebHostEnvironment _env;

    public AdminCatalogMetaController(CatalogMetaService metaService, IWebHostEnvironment env)
    {
        _metaService = metaService;
        _env = env;
    }

    public async Task<IActionResult> Index(int? editCatId = null, int? editBrandId = null)
    {
        var vm = await _metaService.GetCatalogMetaPageAsync();
        if (editCatId.HasValue)
        {
            var cat = vm.Categories.FirstOrDefault(c => c.Id == editCatId.Value);
            if (cat is not null)
            {
                vm.EditCategory = new CategoryFormViewModel
                {
                    Id = cat.Id,
                    ParentId = cat.ParentId,
                    Name = cat.Name,
                    Slug = cat.Slug,
                    DisplayOrder = cat.DisplayOrder,
                    IsActive = cat.IsActive
                };
            }
        }
        if (editBrandId.HasValue)
        {
            var brand = vm.Brands.FirstOrDefault(b => b.Id == editBrandId.Value);
            if (brand is not null)
            {
                vm.EditBrand = new BrandFormViewModel
                {
                    Id = brand.Id,
                    Name = brand.Name,
                    Slug = brand.Slug,
                    LogoUrl = brand.LogoUrl,
                    IsActive = brand.IsActive
                };
            }
        }
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(CategoryFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập đầy đủ tên danh mục.";
            return RedirectToAction(nameof(Index));
        }

        this.SetFlash(await _metaService.SaveCategoryAsync(this.GetUserId()!.Value, model));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        this.SetFlash(await _metaService.DeleteCategoryAsync(this.GetUserId()!.Value, id));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBrand(BrandFormViewModel model, IFormFile? logoFile)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập tên thương hiệu hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var uploadedUrl = await FileUploadHelper.SaveImageAsync(logoFile, _env.WebRootPath, "brands");
        this.SetFlash(await _metaService.SaveBrandAsync(this.GetUserId()!.Value, model, uploadedUrl));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBrand(int id)
    {
        this.SetFlash(await _metaService.DeleteBrandAsync(this.GetUserId()!.Value, id));
        return RedirectToAction(nameof(Index));
    }
}
