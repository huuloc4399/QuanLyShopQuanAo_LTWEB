using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Security;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    [RequirePermission("ORDER_MANAGE")]
    public class CouponManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CouponManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var coupons = await _context.Coupons
                .OrderByDescending(c => c.CouponId)
                .ToListAsync();
            return View(coupons);
        }

        public IActionResult Create()
        {
            return View(new Coupon
            {
                DiscountType = "PERCENT",
                DiscountPercent = 10,
                MinOrderAmount = 200000,
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddMonths(3),
                UsageLimit = 100,
                UsageLimitPerUser = 1,
                IsActive = true
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Coupon coupon)
        {
            ModelState.Remove(nameof(Coupon.Orders));
            ModelState.Remove(nameof(Coupon.CouponUsages));

            coupon.CouponCode = (coupon.CouponCode ?? string.Empty).Trim().ToUpperInvariant();

            if (coupon.EndDate < coupon.StartDate)
            {
                ModelState.AddModelError(nameof(Coupon.EndDate), "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu!");
            }

            if (await _context.Coupons.AnyAsync(c => c.CouponCode == coupon.CouponCode))
            {
                ModelState.AddModelError(nameof(Coupon.CouponCode), "Mã giảm giá này đã tồn tại!");
            }

            NormalizeCouponAmounts(coupon);

            if (!ModelState.IsValid)
            {
                return View(coupon);
            }

            _context.Coupons.Add(coupon);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Đã tạo mã giảm giá \"{coupon.CouponCode}\"!";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null) return NotFound();
            return View(coupon);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Coupon coupon)
        {
            if (id != coupon.CouponId) return NotFound();
            ModelState.Remove(nameof(Coupon.Orders));
            ModelState.Remove(nameof(Coupon.CouponUsages));

            var existing = await _context.Coupons.FindAsync(id);
            if (existing == null) return NotFound();

            coupon.CouponCode = (coupon.CouponCode ?? string.Empty).Trim().ToUpperInvariant();

            if (coupon.EndDate < coupon.StartDate)
            {
                ModelState.AddModelError(nameof(Coupon.EndDate), "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu!");
            }

            if (await _context.Coupons.AnyAsync(c => c.CouponCode == coupon.CouponCode && c.CouponId != id))
            {
                ModelState.AddModelError(nameof(Coupon.CouponCode), "Mã giảm giá đã thuộc về voucher khác!");
            }

            NormalizeCouponAmounts(coupon);

            if (!ModelState.IsValid)
            {
                return View(coupon);
            }

            existing.CouponCode = coupon.CouponCode;
            existing.DiscountType = coupon.DiscountType;
            existing.DiscountValue = coupon.DiscountValue;
            existing.DiscountPercent = coupon.DiscountPercent;
            existing.DiscountAmount = coupon.DiscountAmount;
            existing.MaxDiscountAmount = coupon.MaxDiscountAmount;
            existing.MinOrderAmount = coupon.MinOrderAmount;
            existing.StartDate = coupon.StartDate;
            existing.EndDate = coupon.EndDate;
            existing.UsageLimit = coupon.UsageLimit;
            existing.UsageLimitPerUser = coupon.UsageLimitPerUser;
            existing.IsActive = coupon.IsActive;

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Đã cập nhật mã giảm giá \"{existing.CouponCode}\"!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null) return NotFound();

            coupon.IsActive = !coupon.IsActive;
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Đã {(coupon.IsActive ? "kích hoạt" : "tạm tắt")} mã \"{coupon.CouponCode}\".";
            return RedirectToAction(nameof(Index));
        }

        private static void NormalizeCouponAmounts(Coupon coupon)
        {
            if (coupon.DiscountType == "PERCENT")
            {
                int pct = Math.Clamp(coupon.DiscountPercent ?? 0, 0, 100);
                coupon.DiscountPercent = pct;
                coupon.DiscountAmount = 0;
                coupon.DiscountValue = pct;
            }
            else
            {
                decimal amt = Math.Max(0, coupon.DiscountAmount ?? 0);
                coupon.DiscountType = "FIXED_AMOUNT";
                coupon.DiscountPercent = 0;
                coupon.DiscountAmount = amt;
                coupon.DiscountValue = amt;
            }
        }
    }
}
