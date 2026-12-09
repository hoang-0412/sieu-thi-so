using ECommerce.Models.Enums;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AdminProductsController : Controller
{
    private readonly CatalogService _catalogService;
    private readonly CatalogMetaService _metaService;
    private readonly IWebHostEnvironment _env;

    public AdminProductsController(CatalogService catalogService, CatalogMetaService metaService, IWebHostEnvironment env)
    {
        _catalogService = catalogService;
        _metaService = metaService;
        _env = env;
    }

    public async Task<IActionResult> Index(string? q = null, byte? status = null)
    {
        ViewBag.Query = q;
        ViewBag.StatusFilter = status;
        var products = await _catalogService.GetAdminProductsAsync(q, status);
        return View(products);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid? id = null)
    {
        ViewBag.Categories = await _metaService.GetAllCategoriesFlatAsync();
        ViewBag.Brands = await _metaService.GetAllBrandsAsync();

        if (!id.HasValue)
        {
            return View(new AdminProductFormViewModel());
        }

        var product = await _catalogService.GetProductByIdForAdminAsync(id.Value);
        if (product is null)
        {
            TempData["Error"] = "Không tìm thấy sản phẩm.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.ExistingProduct = product;
        var model = new AdminProductFormViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Slug = product.Slug,
            BrandId = product.BrandId,
            Description = product.Description,
            Status = (ProductStatus)product.Status,
            SelectedCategoryIds = product.Categories.Select(c => c.Id).ToList(),
            ImageUrl = product.ProductImages.FirstOrDefault(i => i.IsPrimary)?.ImageUrl
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdminProductFormViewModel model, IFormFile? imageFile)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = await _metaService.GetAllCategoriesFlatAsync();
            ViewBag.Brands = await _metaService.GetAllBrandsAsync();
            if (model.Id.HasValue) ViewBag.ExistingProduct = await _catalogService.GetProductByIdForAdminAsync(model.Id.Value);
            return View(model);
        }

        var uploadedUrl = await FileUploadHelper.SaveImageAsync(imageFile, _env.WebRootPath, "products");
        if (!string.IsNullOrWhiteSpace(uploadedUrl))
        {
            model.ImageUrl = uploadedUrl;
        }

        var res = await _catalogService.SaveProductAsync(this.GetUserId()!.Value, model);
        this.SetFlash(res);

        if (!res.Success)
        {
            ViewBag.Categories = await _metaService.GetAllCategoriesFlatAsync();
            ViewBag.Brands = await _metaService.GetAllBrandsAsync();
            return View(model);
        }

        return RedirectToAction(nameof(Edit), new { id = res.Data });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(Guid productId, ProductStatus status)
    {
        var res = await _catalogService.ChangeProductStatusAsync(this.GetUserId()!.Value, productId, status);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVariant(AdminVariantCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Thông tin phiên bản chưa hợp lệ.";
            return RedirectToAction(nameof(Edit), new { id = model.ProductId });
        }

        var res = await _catalogService.AddVariantAsync(this.GetUserId()!.Value, model);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = model.ProductId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateVariant(AdminVariantUpdateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Thông tin cập nhật phiên bản chưa hợp lệ.";
            return RedirectToAction(nameof(Edit), new { id = model.ProductId });
        }

        var res = await _catalogService.UpdateVariantAsync(this.GetUserId()!.Value, model);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = model.ProductId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadImages(Guid productId, List<IFormFile>? files, string? imageUrl, Guid? variantId, bool isPrimary = false)
    {
        int added = 0;
        if (files is not null)
        {
            foreach (var f in files)
            {
                var url = await FileUploadHelper.SaveImageAsync(f, _env.WebRootPath, "products");
                if (!string.IsNullOrWhiteSpace(url))
                {
                    var r = await _catalogService.AddProductImageAsync(productId, url, variantId, isPrimary && added == 0);
                    if (r.Success) added++;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(imageUrl))
        {
            var r = await _catalogService.AddProductImageAsync(productId, imageUrl, variantId, isPrimary && added == 0);
            if (r.Success) added++;
        }

        TempData[added > 0 ? "Success" : "Error"] = added > 0
            ? $"Đã thêm {added} ảnh sản phẩm."
            : "Vui lòng chọn file ảnh (.jpg, .png, .webp) hoặc nhập URL ảnh hợp lệ.";
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPrimaryImage(Guid productId, Guid imageId)
    {
        var res = await _catalogService.SetPrimaryImageAsync(productId, imageId);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(Guid productId, Guid imageId)
    {
        var res = await _catalogService.DeleteProductImageAsync(productId, imageId);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = productId });
    }
}
