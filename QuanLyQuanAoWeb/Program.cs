using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;

var builder = WebApplication.CreateBuilder(args);

// 1. Cấu hình DbContext kết nối SQL Server
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 2. Cấu hình Cookie Authentication (Xác thực đăng nhập & phân quyền Admin / Staff / Customer)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
    });

// 3. Cấu hình Session (Phục vụ Giỏ hàng & Đặt hàng theo yêu cầu môn học)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// 4. Cấu hình MVC Controllers & Views
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();

// 5. Cấu hình Cổng thanh toán trực tuyến (VNPay Sandbox & MoMo Sandbox)
builder.Services.Configure<QuanLyQuanAoWeb.Services.Payment.VNPaySettings>(
    builder.Configuration.GetSection(QuanLyQuanAoWeb.Services.Payment.VNPaySettings.SectionName));
builder.Services.Configure<QuanLyQuanAoWeb.Services.Payment.MoMoSettings>(
    builder.Configuration.GetSection(QuanLyQuanAoWeb.Services.Payment.MoMoSettings.SectionName));

builder.Services.AddScoped<QuanLyQuanAoWeb.Services.Payment.IVNPayService, QuanLyQuanAoWeb.Services.Payment.VNPayService>();
builder.Services.AddScoped<QuanLyQuanAoWeb.Services.Payment.IMoMoService, QuanLyQuanAoWeb.Services.Payment.MoMoService>();
builder.Services.AddScoped<QuanLyQuanAoWeb.Services.Security.IPermissionService, QuanLyQuanAoWeb.Services.Security.PermissionService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Tuyến đường cho Area Admin (Quản trị viên)
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

// Tuyến đường mặc định cho Khách hàng
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
