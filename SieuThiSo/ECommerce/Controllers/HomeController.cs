using ECommerce.Services;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

public class HomeController : Controller
{
    private readonly CatalogService _catalogService;

    public HomeController(CatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    public async Task<IActionResult> Index()
    {
        var model = await _catalogService.GetHomeDataAsync();
        return View(model);
    }

    public IActionResult Error()
    {
        return View();
    }
}
