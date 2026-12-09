using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

public class CatalogController : Controller
{
    private readonly CatalogService _catalogService;

    public CatalogController(CatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProductFilterViewModel filter)
    {
        var result = await _catalogService.SearchProductsAsync(filter);
        return View(result);
    }

    [HttpGet("/san-pham/{slug}")]
    public async Task<IActionResult> Detail(string slug)
    {
        var model = await _catalogService.GetProductBySlugAsync(slug);
        if (model is null)
        {
            TempData["Error"] = "Sản phẩm không tồn tại hoặc đã ngừng kinh doanh.";
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }
}
