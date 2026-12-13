using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Services.Security;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    [RequirePermission("PRODUCT_MANAGE")]
    public class ReviewManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReviewManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(bool? approved)
        {
            var query = _context.ProductReviews
                .Include(r => r.Product)
                .Include(r => r.User)
                .Include(r => r.ApprovedByUser)
                .AsQueryable();

            if (approved.HasValue)
            {
                query = query.Where(r => r.IsApproved == approved.Value);
            }

            ViewBag.ApprovedFilter = approved;
            var reviews = await query.OrderByDescending(r => r.CreatedAt).ToListAsync();
            return View(reviews);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleApprove(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review == null) return NotFound();

            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? currentUserId = int.TryParse(uidStr, out int uid) ? uid : null;

            review.IsApproved = !review.IsApproved;
            review.ApprovedByUserId = currentUserId;
            review.ApprovedAt = DateTime.Now;
            review.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["Success"] = review.IsApproved ? "Đã duyệt hiển thị đánh giá!" : "Đã ẩn đánh giá.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review != null)
            {
                _context.ProductReviews.Remove(review);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã xóa đánh giá.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
