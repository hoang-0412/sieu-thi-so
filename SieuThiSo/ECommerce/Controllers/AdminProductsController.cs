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

    public AdminProductsController(CatalogService catalogService)
    {
        _catalogService = catalogService;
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
        ViewBag.Categories = await _catalogService.GetAllCategoriesFlatAsync();
        ViewBag.Brands = await _catalogService.GetAllBrandsAsync();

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
    public async Task<IActionResult> Edit(AdminProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = await _catalogService.GetAllCategoriesFlatAsync();
            ViewBag.Brands = await _catalogService.GetAllBrandsAsync();
            if (model.Id.HasValue) ViewBag.ExistingProduct = await _catalogService.GetProductByIdForAdminAsync(model.Id.Value);
            return View(model);
        }

        var res = await _catalogService.SaveProductAsync(this.GetUserId()!.Value, model);
        TempData[res.Success ? "Success" : "Error"] = res.Message;

        if (!res.Success)
        {
            ViewBag.Categories = await _catalogService.GetAllCategoriesFlatAsync();
            ViewBag.Brands = await _catalogService.GetAllBrandsAsync();
            return View(model);
        }

        return RedirectToAction(nameof(Edit), new { id = res.Data });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVariant(AdminVariantCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Thông tin biến thể chưa hợp lệ.";
            return RedirectToAction(nameof(Edit), new { id = model.ProductId });
        }

        var res = await _catalogService.AddVariantAsync(this.GetUserId()!.Value, model);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = model.ProductId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateVariantPrice(Guid productId, Guid variantId, decimal price, bool isActive)
    {
        var res = await _catalogService.UpdateVariantPriceAsync(this.GetUserId()!.Value, variantId, price, isActive);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Edit), new { id = productId });
    }
}
