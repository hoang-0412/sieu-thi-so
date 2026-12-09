using ECommerce.Models;
using ECommerce.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EcommerceDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<PasswordHasher<User>>();

        // Ensure 4 core roles exist
        var roleDefinitions = new (string Name, string Desc)[]
        {
            (RoleNames.Customer, "Khách hàng đã đăng ký"),
            (RoleNames.Sales, "Nhân viên bán hàng - xử lý đơn và thanh toán"),
            (RoleNames.Warehouse, "Nhân viên kho - nhập xuất và kiểm kê"),
            (RoleNames.Admin, "Quản trị viên toàn quyền")
        };

        foreach (var (name, desc) in roleDefinitions)
        {
            if (!await db.Roles.AnyAsync(r => r.Name == name))
            {
                db.Roles.Add(new Role { Name = name, Description = desc });
            }
        }
        await db.SaveChangesAsync();

        var roles = await db.Roles.ToDictionaryAsync(r => r.Name);

        // Seed demo users
        if (!await db.Users.AnyAsync())
        {
            var admin = CreateUser(hasher, "admin@sieuthiso.vn", "Admin@123", "Nguyễn Quản Trị", "0901000001", roles[RoleNames.Admin]);
            var sales = CreateUser(hasher, "sales@sieuthiso.vn", "Sales@123", "Trần Bán Hàng", "0901000002", roles[RoleNames.Sales]);
            var warehouse = CreateUser(hasher, "warehouse@sieuthiso.vn", "Warehouse@123", "Lê Thủ Kho", "0901000003", roles[RoleNames.Warehouse]);
            var customer = CreateUser(hasher, "khachhang@sieuthiso.vn", "Customer@123", "Phạm Minh Anh", "0909123456", roles[RoleNames.Customer]);

            db.Users.AddRange(admin, sales, warehouse, customer);

            db.Addresses.AddRange(
                new Address
                {
                    Id = Guid.NewGuid(),
                    UserId = customer.Id,
                    RecipientName = "Phạm Minh Anh",
                    PhoneNumber = "0909123456",
                    Province = "TP. Hồ Chí Minh",
                    District = "Quận 1",
                    Ward = "Phường Bến Nghé",
                    StreetAddress = "123 Nguyễn Huệ",
                    IsDefault = true,
                    CreatedAt = DateTime.UtcNow
                },
                new Address
                {
                    Id = Guid.NewGuid(),
                    UserId = customer.Id,
                    RecipientName = "Phạm Minh Anh (Văn phòng)",
                    PhoneNumber = "0909123456",
                    Province = "Hà Nội",
                    District = "Quận Cầu Giấy",
                    Ward = "Phường Dịch Vọng Hậu",
                    StreetAddress = "88 Duy Tân",
                    IsDefault = false,
                    CreatedAt = DateTime.UtcNow
                });

            await db.SaveChangesAsync();
        }

        // Seed categories, brands, products, inventory
        if (!await db.Categories.AnyAsync())
        {
            var catPhone = new Category { Name = "Điện thoại & Tablet", Slug = "dien-thoai-tablet", DisplayOrder = 1, IsActive = true };
            var catLaptop = new Category { Name = "Laptop & PC", Slug = "laptop-pc", DisplayOrder = 2, IsActive = true };
            var catAcc = new Category { Name = "Phụ kiện công nghệ", Slug = "phu-kien-cong-nghe", DisplayOrder = 3, IsActive = true };
            var catSmart = new Category { Name = "Thiết bị thông minh", Slug = "thiet-bi-thong-minh", DisplayOrder = 4, IsActive = true };

            db.Categories.AddRange(catPhone, catLaptop, catAcc, catSmart);
            await db.SaveChangesAsync();

            var subIphone = new Category { ParentId = catPhone.Id, Name = "Smartphone Flagship", Slug = "smartphone-flagship", DisplayOrder = 1, IsActive = true };
            var subTablet = new Category { ParentId = catPhone.Id, Name = "Máy tính bảng", Slug = "may-tinh-bang", DisplayOrder = 2, IsActive = true };
            var subUltra = new Category { ParentId = catLaptop.Id, Name = "Ultrabook Văn phòng", Slug = "ultrabook-van-phong", DisplayOrder = 1, IsActive = true };
            var subGaming = new Category { ParentId = catLaptop.Id, Name = "Laptop Gaming", Slug = "laptop-gaming", DisplayOrder = 2, IsActive = true };
            var subAudio = new Category { ParentId = catAcc.Id, Name = "Tai nghe & Âm thanh", Slug = "tai-nghe-am-thanh", DisplayOrder = 1, IsActive = true };
            var subGear = new Category { ParentId = catAcc.Id, Name = "Chuột & Bàn phím", Slug = "chuot-ban-phim", DisplayOrder = 2, IsActive = true };

            db.Categories.AddRange(subIphone, subTablet, subUltra, subGaming, subAudio, subGear);
            await db.SaveChangesAsync();

            var bApple = new Brand { Name = "Apple", Slug = "apple", IsActive = true };
            var bSamsung = new Brand { Name = "Samsung", Slug = "samsung", IsActive = true };
            var bSony = new Brand { Name = "Sony", Slug = "sony", IsActive = true };
            var bLogitech = new Brand { Name = "Logitech", Slug = "logitech", IsActive = true };
            var bXiaomi = new Brand { Name = "Xiaomi", Slug = "xiaomi", IsActive = true };
            var bAsus = new Brand { Name = "ASUS", Slug = "asus", IsActive = true };

            db.Brands.AddRange(bApple, bSamsung, bSony, bLogitech, bXiaomi, bAsus);
            await db.SaveChangesAsync();

            var adminUser = await db.Users.FirstAsync(u => u.Email == "admin@sieuthiso.vn");

            // Seed 10 products across Active, Discontinued (BR-09), Draft
            SeedProduct(db, adminUser.Id, "iPhone 16 Pro Max", "iphone-16-pro-max", bApple.Id,
                new[] { catPhone, subIphone }, ProductStatus.Active, "/images/products/phone.svg",
                "Chip A18 Pro mạnh mẽ, khung Titan siêu bền, camera 48MP ProRAW quay 4K 120fps.",
                new (string Sku, string Size, string Color, decimal Price, int Weight, int Stock, int Min)[]
                {
                    ("IP16PM-256-TI", "256GB", "Titan Sa Mạc", 31990000m, 227, 25, 5),
                    ("IP16PM-512-BK", "512GB", "Titan Đen", 37490000m, 227, 4, 5) // Low stock demo!
                });

            SeedProduct(db, adminUser.Id, "Samsung Galaxy S25 Ultra", "samsung-galaxy-s25-ultra", bSamsung.Id,
                new[] { catPhone, subIphone }, ProductStatus.Active, "/images/products/phone.svg",
                "Galaxy AI thế hệ mới, bút S-Pen tích hợp, màn hình Dynamic AMOLED 2X 6.9 inch.",
                new[]
                {
                    ("S25U-256-BL", "256GB", "Xanh Titan", 29490000m, 218, 18, 5),
                    ("S25U-512-GY", "512GB", "Xám Bạc", 33490000m, 218, 12, 5)
                });

            SeedProduct(db, adminUser.Id, "iPad Air M2 11 inch", "ipad-air-m2-11", bApple.Id,
                new[] { catPhone, subTablet }, ProductStatus.Active, "/images/products/tablet.svg",
                "Hiệu năng chip M2 vượt trội, hỗ trợ Apple Pencil Pro cho học tập và sáng tạo.",
                new[]
                {
                    ("IPAD-M2-128-GY", "128GB WiFi", "Xám Không Gian", 16490000m, 462, 20, 5),
                    ("IPAD-M2-256-BL", "256GB WiFi", "Xanh Dương", 19290000m, 462, 10, 5)
                });

            SeedProduct(db, adminUser.Id, "MacBook Air M3 13 inch", "macbook-air-m3-13", bApple.Id,
                new[] { catLaptop, subUltra }, ProductStatus.Active, "/images/products/laptop.svg",
                "Thiết kế mỏng nhẹ 1.24kg, thời lượng pin 18 giờ, chip Apple M3 8-core GPU.",
                new[]
                {
                    ("MBA-M3-16-256", "16GB/256GB", "Midnight", 27990000m, 1240, 14, 5),
                    ("MBA-M3-16-512", "16GB/512GB", "Starlight", 32990000m, 1240, 8, 5)
                });

            SeedProduct(db, adminUser.Id, "ASUS ROG Strix G16 Gaming", "asus-rog-strix-g16", bAsus.Id,
                new[] { catLaptop, subGaming }, ProductStatus.Active, "/images/products/laptop.svg",
                "Intel Core i7-13650HX, RTX 4060 8GB, màn hình 165Hz ROG Nebula sắc nét.",
                new[]
                {
                    ("ROG-G16-4060", "16GB/512GB", "Eclipse Gray", 34990000m, 2500, 9, 3)
                });

            SeedProduct(db, adminUser.Id, "Tai nghe Sony WH-1000XM5", "sony-wh-1000xm5", bSony.Id,
                new[] { catAcc, subAudio }, ProductStatus.Active, "/images/products/headphone.svg",
                "Chống ồn chủ động hàng đầu với 8 micro, pin 30 giờ, hỗ trợ LDAC Hi-Res Audio.",
                new[]
                {
                    ("SONY-XM5-BLK", "Standard", "Đen Nhám", 6990000m, 250, 30, 5),
                    ("SONY-XM5-SLV", "Standard", "Bạc Platinum", 6990000m, 250, 3, 5) // Low stock demo!
                });

            SeedProduct(db, adminUser.Id, "Chuột Logitech MX Master 3S", "logitech-mx-master-3s", bLogitech.Id,
                new[] { catAcc, subGear }, ProductStatus.Active, "/images/products/accessory.svg",
                "Cảm biến Darkfield 8000 DPI, cuộn MagSpeed siêu êm, kết nối 3 thiết bị.",
                new[]
                {
                    ("LOGI-MX3S-GR", "Standard", "Graphite", 2390000m, 141, 40, 8),
                    ("LOGI-MX3S-WH", "Standard", "Pale Gray", 2450000m, 141, 22, 8)
                });

            SeedProduct(db, adminUser.Id, "Bàn phím cơ Logitech G Pro X", "logitech-g-pro-x", bLogitech.Id,
                new[] { catAcc, subGear }, ProductStatus.Active, "/images/products/accessory.svg",
                "Layout TKL nhỏ gọn cho eSports, switch GX Red gõ êm, LED RGB LIGHTSYNC.",
                new[]
                {
                    ("LOGI-GPROX-RD", "TKL GX Red", "Đen", 2890000m, 980, 15, 5)
                });

            SeedProduct(db, adminUser.Id, "Đồng hồ Xiaomi Watch S3", "xiaomi-watch-s3", bXiaomi.Id,
                new[] { catSmart }, ProductStatus.Active, "/images/products/watch.svg",
                "Viền bezel tháo lắp linh hoạt, màn hình AMOLED 1.43 inch, pin đến 15 ngày.",
                new[]
                {
                    ("XIAOMI-WS3-BK", "47mm", "Đen", 3190000m, 120, 35, 6),
                    ("XIAOMI-WS3-SL", "47mm", "Bạc", 3190000m, 120, 20, 6)
                });

            SeedProduct(db, adminUser.Id, "Camera Xiaomi Smart C400 2.5K", "xiaomi-smart-c400", bXiaomi.Id,
                new[] { catSmart }, ProductStatus.Active, "/images/products/smart.svg",
                "Độ phân giải 2.5K 4MP, xoay 360 độ, phát hiện người thông minh bằng AI.",
                new[]
                {
                    ("XIAOMI-C400", "2.5K", "Trắng", 990000m, 318, 50, 10)
                });

            // Discontinued product
            SeedProduct(db, adminUser.Id, "iPhone 13 Mini", "iphone-13-mini-ngung-ban", bApple.Id,
                new[] { catPhone }, ProductStatus.Discontinued, "/images/products/phone.svg",
                "Phiên bản iPhone nhỏ gọn màn hình Super Retina XDR 5.4 inch, chip A15 Bionic.",
                new[]
                {
                    ("IP13M-128-RED", "128GB", "Đỏ", 13990000m, 141, 5, 2)
                });

            // Draft product
            SeedProduct(db, adminUser.Id, "Galaxy Z Fold 7", "galaxy-z-fold-7-draft", bSamsung.Id,
                new[] { catPhone }, ProductStatus.Draft, "/images/products/phone.svg",
                "Sản phẩm đang ở trạng thái Nháp chưa mở bán.",
                new[]
                {
                    ("ZFOLD7-512", "512GB", "Bạc", 44990000m, 239, 10, 2)
                });

            await db.SaveChangesAsync();
        }

        // Seed vouchers (CK_Vouchers_Type: 1=%, 2=Fixed, 3=FreeShip; EndDate > StartDate)
        if (!await db.Vouchers.AnyAsync())
        {
            var now = DateTime.UtcNow;
            db.Vouchers.AddRange(
                new Voucher
                {
                    Id = Guid.NewGuid(),
                    Code = "WELCOME10",
                    DiscountType = (byte)VoucherDiscountType.Percentage,
                    DiscountValue = 10,
                    MaxDiscountAmount = 500000m,
                    MinOrderValue = 500000m,
                    StartDate = now.AddDays(-7),
                    EndDate = now.AddMonths(3),
                    MaxTotalUses = 500,
                    CurrentUses = 0,
                    MaxUsesPerUser = 2,
                    IsActive = true,
                    CreatedAt = now
                },
                new Voucher
                {
                    Id = Guid.NewGuid(),
                    Code = "GIAM200K",
                    DiscountType = (byte)VoucherDiscountType.FixedAmount,
                    DiscountValue = 200000m,
                    MaxDiscountAmount = null,
                    MinOrderValue = 2000000m,
                    StartDate = now.AddDays(-7),
                    EndDate = now.AddMonths(3),
                    MaxTotalUses = 300,
                    CurrentUses = 0,
                    MaxUsesPerUser = 1,
                    IsActive = true,
                    CreatedAt = now
                },
                new Voucher
                {
                    Id = Guid.NewGuid(),
                    Code = "FREESHIP",
                    DiscountType = (byte)VoucherDiscountType.FreeShipping,
                    DiscountValue = 0m,
                    MaxDiscountAmount = 50000m,
                    MinOrderValue = 300000m,
                    StartDate = now.AddDays(-7),
                    EndDate = now.AddMonths(3),
                    MaxTotalUses = 1000,
                    CurrentUses = 0,
                    MaxUsesPerUser = 3,
                    IsActive = true,
                    CreatedAt = now
                },
                new Voucher
                {
                    Id = Guid.NewGuid(),
                    Code = "VIP1TR",
                    DiscountType = (byte)VoucherDiscountType.FixedAmount,
                    DiscountValue = 1000000m,
                    MaxDiscountAmount = null,
                    MinOrderValue = 15000000m,
                    StartDate = now.AddDays(-7),
                    EndDate = now.AddMonths(3),
                    MaxTotalUses = 100,
                    CurrentUses = 0,
                    MaxUsesPerUser = 1,
                    IsActive = true,
                    CreatedAt = now
                });
            await db.SaveChangesAsync();
        }

        // Seed 2 realistic sample orders so Dashboard, Reports, BR-05 & BR-07 work immediately
        if (!await db.Orders.AnyAsync())
        {
            var customer = await db.Users.FirstAsync(u => u.Email == "khachhang@sieuthiso.vn");
            var sales = await db.Users.FirstAsync(u => u.Email == "sales@sieuthiso.vn");
            var mouseVariant = await db.ProductVariants.FirstAsync(v => v.Sku == "LOGI-MX3S-GR");
            var iphoneVariant = await db.ProductVariants.FirstAsync(v => v.Sku == "IP16PM-256-TI");

            // Order 1: Delivered 2 days ago (eligible for BR-07 7-day return demo!)
            var deliveredOrderId = Guid.NewGuid();
            var deliveredAt = DateTime.UtcNow.AddDays(-2);
            db.Orders.Add(new Order
            {
                Id = deliveredOrderId,
                OrderCode = "DH20261207001",
                UserId = customer.Id,
                Status = (byte)OrderStatus.Delivered,
                PaymentMethod = (byte)PaymentMethodType.VNPay,
                RequiresCallConfirm = false,
                SubTotal = mouseVariant.Price,
                ShippingFee = 22000m,
                DiscountAmount = 0m,
                TotalAmount = mouseVariant.Price + 22000m,
                ShippingRecipientName = "Phạm Minh Anh",
                ShippingPhone = "0909123456",
                ShippingFullAddress = "123 Nguyễn Huệ, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh",
                DeliveredAt = deliveredAt,
                CreatedAt = deliveredAt.AddDays(-2)
            });
            db.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = deliveredOrderId,
                VariantId = mouseVariant.Id,
                ProductName = "Chuột Logitech MX Master 3S",
                Sku = mouseVariant.Sku,
                VariantInfo = "Standard / Graphite",
                UnitPrice = mouseVariant.Price,
                Quantity = 1
            });
            db.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                OrderId = deliveredOrderId,
                PaymentMethod = (byte)PaymentMethodType.VNPay,
                Amount = mouseVariant.Price + 22000m,
                Status = (byte)PaymentStatus.Paid,
                TransactionCode = "VNP202612070915",
                IdempotencyKey = "SEED-DH20261207001",
                PaidAt = deliveredAt.AddDays(-2),
                CreatedAt = deliveredAt.AddDays(-2)
            });
            db.Shipments.Add(new Shipment
            {
                Id = Guid.NewGuid(),
                OrderId = deliveredOrderId,
                CarrierName = "Giao Hàng Nhanh",
                TrackingNumber = "GHN-20261207001",
                ShippingRegion = "Nội thành HN/HCM",
                TotalWeightGram = 141,
                ShippingFee = 22000m,
                Status = (byte)ShipmentStatus.Delivered,
                ShippedAt = deliveredAt.AddDays(-1),
                DeliveredAt = deliveredAt
            });
            db.OrderStatusHistories.AddRange(
                new OrderStatusHistory { OrderId = deliveredOrderId, FromStatus = null, ToStatus = (byte)OrderStatus.PendingPayment, ChangedByUserId = customer.Id, Reason = "Khách tạo đơn VNPay", ChangedAt = deliveredAt.AddDays(-2) },
                new OrderStatusHistory { OrderId = deliveredOrderId, FromStatus = (byte)OrderStatus.PendingPayment, ToStatus = (byte)OrderStatus.PendingConfirmation, ChangedByUserId = customer.Id, Reason = "Thanh toán VNPay thành công", ChangedAt = deliveredAt.AddDays(-2).AddMinutes(2) },
                new OrderStatusHistory { OrderId = deliveredOrderId, FromStatus = (byte)OrderStatus.PendingConfirmation, ToStatus = (byte)OrderStatus.Confirmed, ChangedByUserId = sales.Id, Reason = "Xác nhận đơn", ChangedAt = deliveredAt.AddDays(-2).AddHours(1) },
                new OrderStatusHistory { OrderId = deliveredOrderId, FromStatus = (byte)OrderStatus.Shipping, ToStatus = (byte)OrderStatus.Delivered, ChangedByUserId = sales.Id, Reason = "Giao thành công", ChangedAt = deliveredAt }
            );

            // Order 2: PendingConfirmation COD > 5.000.000₫ (demos BR-05 call confirmation)
            var codOrderId = Guid.NewGuid();
            var codTime = DateTime.UtcNow.AddHours(-3);
            var ipInv = await db.InventoryItems.FirstAsync(i => i.VariantId == iphoneVariant.Id);
            ipInv.QuantityReserved += 1;

            db.Orders.Add(new Order
            {
                Id = codOrderId,
                OrderCode = "DH20261209002",
                UserId = customer.Id,
                Status = (byte)OrderStatus.PendingConfirmation,
                PaymentMethod = (byte)PaymentMethodType.COD,
                RequiresCallConfirm = true,
                SubTotal = iphoneVariant.Price,
                ShippingFee = 22000m,
                DiscountAmount = 0m,
                TotalAmount = iphoneVariant.Price + 22000m,
                ShippingRecipientName = "Phạm Minh Anh",
                ShippingPhone = "0909123456",
                ShippingFullAddress = "123 Nguyễn Huệ, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh",
                Note = "Giao giờ hành chính",
                CreatedAt = codTime
            });
            db.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = codOrderId,
                VariantId = iphoneVariant.Id,
                ProductName = "iPhone 16 Pro Max",
                Sku = iphoneVariant.Sku,
                VariantInfo = "256GB / Titan Sa Mạc",
                UnitPrice = iphoneVariant.Price,
                Quantity = 1
            });
            db.StockReservations.Add(new StockReservation
            {
                Id = Guid.NewGuid(),
                OrderId = codOrderId,
                VariantId = iphoneVariant.Id,
                Quantity = 1,
                Status = (byte)ReservationStatus.Active,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                CreatedAt = codTime
            });
            db.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                OrderId = codOrderId,
                PaymentMethod = (byte)PaymentMethodType.COD,
                Amount = iphoneVariant.Price + 22000m,
                Status = (byte)PaymentStatus.Pending,
                IdempotencyKey = "SEED-DH20261209002",
                CreatedAt = codTime
            });
            db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = codOrderId,
                FromStatus = null,
                ToStatus = (byte)OrderStatus.PendingConfirmation,
                ChangedByUserId = customer.Id,
                Reason = "Tạo đơn COD trên 5.000.000₫, chờ gọi xác nhận",
                ChangedAt = codTime
            });

            await db.SaveChangesAsync();
        }

        // Sanitize any legacy non-UI labels in previously seeded database rows
        var legacyProducts = await db.Products
            .Where(p => p.Name.Contains("Ngừng kinh doanh") || p.Name.Contains("Bản Nháp") || (p.Description != null && p.Description.Contains("BR-09")))
            .ToListAsync();
        foreach (var lp in legacyProducts)
        {
            if (lp.Slug == "iphone-13-mini-ngung-ban")
            {
                lp.Name = "iPhone 13 Mini";
                lp.Description = "Phiên bản iPhone nhỏ gọn màn hình Super Retina XDR 5.4 inch, chip A15 Bionic.";
            }
            else if (lp.Slug == "galaxy-z-fold-7-draft")
            {
                lp.Name = "Galaxy Z Fold 7";
            }
        }

        var legacyHistories = await db.OrderStatusHistories
            .Where(h => h.Reason != null && (h.Reason.Contains("BR-0") || h.Reason.Contains("BR-1")))
            .ToListAsync();
        foreach (var lh in legacyHistories)
        {
            lh.Reason = System.Text.RegularExpressions.Regex.Replace(lh.Reason!, @"\s*\(BR-\d{2}\)", string.Empty).Trim();
        }

        var legacyPayments = await db.Payments
            .Where(p => p.TransactionCode == "VNPAY-DEMO-001")
            .ToListAsync();
        foreach (var lpay in legacyPayments)
        {
            lpay.TransactionCode = "VNP202612070915";
        }

        if (legacyProducts.Count > 0 || legacyHistories.Count > 0 || legacyPayments.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    private static User CreateUser(PasswordHasher<User> hasher, string email, string password, string fullName, string phone, Role role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PhoneNumber = phone,
            FullName = fullName,
            IsEmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        user.Roles.Add(role);
        return user;
    }

    private static void SeedProduct(
        EcommerceDbContext db,
        Guid adminId,
        string name,
        string slug,
        int brandId,
        Category[] categories,
        ProductStatus status,
        string imageUrl,
        string description,
        (string Sku, string Size, string Color, decimal Price, int Weight, int Stock, int Min)[] variants)
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            BrandId = brandId,
            Name = name,
            Slug = slug,
            Description = description,
            Status = (byte)status,
            CreatedAt = DateTime.UtcNow
        };
        foreach (var c in categories) product.Categories.Add(c);
        db.Products.Add(product);

        db.ProductImages.Add(new ProductImage
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            ImageUrl = imageUrl,
            IsPrimary = true,
            DisplayOrder = 1
        });

        foreach (var v in variants)
        {
            var vId = Guid.NewGuid();
            db.ProductVariants.Add(new ProductVariant
            {
                Id = vId,
                ProductId = product.Id,
                Sku = v.Sku,
                Size = v.Size,
                Color = v.Color,
                Price = v.Price,
                WeightGram = v.Weight,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
            db.InventoryItems.Add(new InventoryItem
            {
                VariantId = vId,
                QuantityOnHand = v.Stock,
                QuantityReserved = 0,
                MinStockThreshold = v.Min,
                UpdatedAt = DateTime.UtcNow
            });
            db.StockMovements.Add(new StockMovement
            {
                VariantId = vId,
                MovementType = (byte)StockMovementType.StockIn,
                QuantityChange = v.Stock,
                Note = "Nhập kho dữ liệu mẫu ban đầu",
                CreatedByUserId = adminId,
                CreatedAt = DateTime.UtcNow
            });
        }
    }
}
