using ECommerce.BackgroundServices;
using ECommerce.Data;
using ECommerce.Models;
using ECommerce.Models.Enums;
using ECommerce.Security;
using ECommerce.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddDataProtection();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(7);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<EcommerceDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddAuthentication(options =>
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

builder.Services.AddAuthorization(options =>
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

// Security & Domain Services
builder.Services.AddScoped<PasswordHasher<User>>();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddSingleton<TokenProtectionService>();
builder.Services.AddSingleton<ShippingCalculator>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<VoucherService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<ReportService>();

// BR-02: Auto-cancel unpaid online orders after 30 minutes
builder.Services.AddHostedService<ExpiredOrderCleanupService>();

var app = builder.Build();

try
{
    await DbInitializer.SeedAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Database initialization/seeding skipped or failed. Check SQL Server connection.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapControllers();

app.Run();
