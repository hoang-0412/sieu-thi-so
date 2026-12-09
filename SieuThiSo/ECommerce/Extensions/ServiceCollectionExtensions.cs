using ECommerce.BackgroundServices;
using ECommerce.Configuration;
using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddECommerceInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StoreSettings>(configuration.GetSection(StoreSettings.SectionName));
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddDataProtection();
        services.AddSession(options =>
        {
            options.IdleTimeout = TimeSpan.FromDays(7);
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
        });

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<EcommerceDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.LoginPath = "/Account/Login";
                options.LogoutPath = "/Account/Logout";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.ExpireTimeSpan = TimeSpan.FromDays(7);
                options.SlidingExpiration = true;
            })
            .AddScheme<AuthenticationSchemeOptions, JwtBearerAuthHandler>(JwtBearerAuthHandler.SchemeName, _ => { });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("StaffOnly", policy =>
                policy.RequireRole(RoleNames.Admin, RoleNames.Sales, RoleNames.Warehouse));
            options.AddPolicy("SalesOrAdmin", policy =>
                policy.RequireRole(RoleNames.Admin, RoleNames.Sales));
            options.AddPolicy("WarehouseOrAdmin", policy =>
                policy.RequireRole(RoleNames.Admin, RoleNames.Warehouse));
            options.AddPolicy("AdminOnly", policy =>
                policy.RequireRole(RoleNames.Admin));
        });

        return services;
    }

    public static IServiceCollection AddECommerceApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<PasswordHasher<User>>();
        services.AddSingleton<JwtService>();
        services.AddSingleton<TokenProtectionService>();
        services.AddSingleton<ShippingCalculator>();
        services.AddScoped<AuditService>();
        services.AddScoped<AuthService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<CatalogMetaService>();
        services.AddScoped<CartService>();
        services.AddScoped<VoucherService>();
        services.AddScoped<OrderService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<InventoryService>();
        services.AddScoped<ReportService>();
        services.AddHostedService<ExpiredOrderCleanupService>();

        return services;
    }
}
