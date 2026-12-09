namespace ECommerce.ViewModels;

public class CategoryNodeViewModel
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public List<CategoryNodeViewModel> Children { get; set; } = [];
}

public class ProductCardViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? BrandName { get; set; }
    public string? BrandSlug { get; set; }
    public string ImageUrl { get; set; } = "/images/products/default.svg";
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public int TotalAvailable { get; set; }
    public Guid? DefaultVariantId { get; set; }
    public string? DefaultSku { get; set; }
    public List<string> CategoryNames { get; set; } = [];
    public byte Status { get; set; }
}

public class ProductFilterViewModel
{
    public string? Q { get; set; }
    public string? Category { get; set; }
    public int? BrandId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string Sort { get; set; } = "newest";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public class ProductSearchResultViewModel
{
    public ProductFilterViewModel Filter { get; set; } = new();
    public List<ProductCardViewModel> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)Math.Max(1, Filter.PageSize));
    public List<CategoryNodeViewModel> Categories { get; set; } = [];
    public List<ECommerce.Models.Brand> Brands { get; set; } = [];
    public long ElapsedMs { get; set; }
}

public class HomeIndexViewModel
{
    public List<CategoryNodeViewModel> Categories { get; set; } = [];
    public List<ECommerce.Models.Brand> Brands { get; set; } = [];
    public List<ProductCardViewModel> FeaturedProducts { get; set; } = [];
    public List<ProductCardViewModel> BestSellers { get; set; } = [];
    public List<ECommerce.Models.Voucher> ActiveVouchers { get; set; } = [];
}

public class ProductVariantOptionViewModel
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Size { get; set; }
    public string? Color { get; set; }
    public decimal Price { get; set; }
    public int WeightGram { get; set; }
    public int AvailableStock { get; set; }
    public int MinStockThreshold { get; set; }
    public bool IsActive { get; set; }
}

public class ProductImageItemVm
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public Guid? VariantId { get; set; }
}

public class ProductDetailViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? BrandName { get; set; }
    public byte Status { get; set; }
    public List<string> CategoryNames { get; set; } = [];
    public List<string> Images { get; set; } = [];
    public List<ProductImageItemVm> ImageItems { get; set; } = [];
    public List<ProductVariantOptionViewModel> Variants { get; set; } = [];
    public List<ProductCardViewModel> RelatedProducts { get; set; } = [];
}
