using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Security;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    [RequirePermission("CATEGORY_MANAGE")]
    public class CategoryManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CategoryManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Danh sách danh mục
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .Include(c => c.Products)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.CategoryId)
                .ToListAsync();
            return View(categories);
        }

        // 2. GET: Thêm mới danh mục
        public IActionResult Create()
        {
            return View(new Category { IsActive = true });
        }

        // POST: Thêm mới danh mục
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Category category)
        {
            ModelState.Remove(nameof(Category.Products));

            category.CategoryName = (category.CategoryName ?? string.Empty).Trim();
            category.Slug = string.IsNullOrWhiteSpace(category.Slug)
                ? GenerateSlug(category.CategoryName)
                : GenerateSlug(category.Slug);

            if (!string.IsNullOrEmpty(category.Slug) &&
                await _context.Categories.AnyAsync(c => c.Slug == category.Slug))
            {
                ModelState.AddModelError(nameof(Category.Slug), "Đường dẫn (Slug) này đã tồn tại!");
            }

            if (ModelState.IsValid)
            {
                _context.Add(category);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã thêm danh mục \"{category.CategoryName}\" thành công!";
                return RedirectToAction(nameof(Index));
            }
            return View(category);
        }

        // 3. GET: Sửa danh mục
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var category = await _context.Categories.FindAsync(id);
            if (category == null) return NotFound();

            return View(category);
        }

        // POST: Sửa danh mục
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Category category)
        {
            if (id != category.CategoryId) return NotFound();

            ModelState.Remove(nameof(Category.Products));
            category.CategoryName = (category.CategoryName ?? string.Empty).Trim();
            category.Slug = string.IsNullOrWhiteSpace(category.Slug)
                ? GenerateSlug(category.CategoryName)
                : GenerateSlug(category.Slug);

            if (!string.IsNullOrEmpty(category.Slug) &&
                await _context.Categories.AnyAsync(c => c.Slug == category.Slug && c.CategoryId != id))
            {
                ModelState.AddModelError(nameof(Category.Slug), "Đường dẫn (Slug) này đã thuộc danh mục khác!");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Đã cập nhật danh mục \"{category.CategoryName}\"!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await _context.Categories.AnyAsync(e => e.CategoryId == category.CategoryId))
                        return NotFound();
                    throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(category);
        }

        // 4. GET: Hiển thị trang xác nhận xóa danh mục
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var category = await _context.Categories
                .FirstOrDefaultAsync(m => m.CategoryId == id);

            if (category == null) return NotFound();

            var hasProducts = await _context.Products.AnyAsync(p => p.CategoryId == id);
            if (hasProducts)
            {
                TempData["Error"] = "Không thể xóa danh mục này vì vẫn còn sản phẩm thuộc về nó!";
            }

            return View(category);
        }

        // POST: Xác nhận xóa danh mục
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category != null)
            {
                var hasProducts = await _context.Products.AnyAsync(p => p.CategoryId == id);
                if (hasProducts)
                {
                    TempData["Error"] = "Không thể xóa danh mục này vì vẫn còn sản phẩm thuộc về nó!";
                    return RedirectToAction(nameof(Index));
                }

                _context.Categories.Remove(category);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã xóa danh mục \"{category.CategoryName}\"!";
            }
            return RedirectToAction(nameof(Index));
        }

        private static string GenerateSlug(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'd' : c);
                }
            }
            string clean = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
            clean = Regex.Replace(clean, @"[^a-z0-9\s-]", "");
            clean = Regex.Replace(clean, @"\s+", "-").Trim('-');
            return clean;
        }
    }
}
