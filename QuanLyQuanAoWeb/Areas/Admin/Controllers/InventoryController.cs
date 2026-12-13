using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Security;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    [RequirePermission("INVENTORY_MANAGE")]
    public class InventoryController : Controller
    {
        private readonly ApplicationDbContext _context;

        public InventoryController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Hiển thị danh sách tồn kho tổng quan kèm tồn khả dụng & lịch sử kiểm kê gần nhất
        public async Task<IActionResult> Index()
        {
            var products = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Reservations.Where(r => r.Status == "ACTIVE"))
                .Where(p => p.IsActive)
                .OrderBy(p => p.ProductId)
                .ToListAsync();

            var recentTransactions = await _context.InventoryTransactions
                .Include(t => t.Variant)
                    .ThenInclude(v => v!.Product)
                .Include(t => t.CreatedByUser)
                .OrderByDescending(t => t.CreatedAt)
                .Take(15)
                .ToListAsync();

            ViewBag.RecentTransactions = recentTransactions;
            return View(products);
        }

        // 2. GET: Hiển thị trang cập nhật kho kèm Size, Color và số lượng đang giữ đơn (ACTIVE)
        public async Task<IActionResult> EditStock(int? id)
        {
            if (id == null) return NotFound();

            var product = await _context.Products
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Size)
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Color)
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Reservations.Where(r => r.Status == "ACTIVE"))
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null) return NotFound();

            return View(product);
        }

        // 3. POST: Lưu số lượng tồn kho mới và ghi nhận bút toán ADJUSTMENT vào InventoryTransactions
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStock(int ProductId, Dictionary<int, int> variantQuantities, string? note)
        {
            var product = await _context.Products
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Reservations.Where(r => r.Status == "ACTIVE"))
                .FirstOrDefaultAsync(p => p.ProductId == ProductId);

            if (product == null) return NotFound();

            if (variantQuantities == null || !variantQuantities.Any())
            {
                TempData["Error"] = "Không có dữ liệu số lượng để cập nhật.";
                return RedirectToAction(nameof(EditStock), new { id = ProductId });
            }

            foreach (var variant in product.Variants)
            {
                if (!variantQuantities.TryGetValue(variant.VariantId, out int newQty)) continue;

                if (newQty < 0)
                {
                    TempData["Error"] = $"Số lượng tồn kho của mã {variant.SKU} không được âm!";
                    return RedirectToAction(nameof(EditStock), new { id = ProductId });
                }

                int activeReserved = variant.Reservations.Sum(r => r.Quantity);
                if (newQty < activeReserved)
                {
                    TempData["Error"] = $"Mã {variant.SKU} hiện đang có {activeReserved} sản phẩm được giữ cho đơn hàng chưa xử lý. Tồn kho vật lý không thể nhỏ hơn {activeReserved}!";
                    return RedirectToAction(nameof(EditStock), new { id = ProductId });
                }
            }

            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? currentUserId = int.TryParse(uidStr, out int uid) ? uid : null;
            int updatedCount = 0;

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                foreach (var variant in product.Variants)
                {
                    if (!variantQuantities.TryGetValue(variant.VariantId, out int newQty)) continue;

                    int delta = newQty - variant.StockQuantity;
                    if (delta == 0) continue;

                    variant.StockQuantity = newQty;
                    variant.UpdatedAt = DateTime.Now;

                    _context.InventoryTransactions.Add(new InventoryTransaction
                    {
                        VariantId = variant.VariantId,
                        QuantityDelta = delta,
                        TransactionType = "ADJUSTMENT",
                        SourceType = "AUDIT",
                        SourceId = variant.VariantId,
                        IdempotencyKey = $"ADJ-{variant.VariantId}-{Guid.NewGuid():N}",
                        CreatedByUserId = currentUserId,
                        CreatedAt = DateTime.Now,
                        Note = string.IsNullOrWhiteSpace(note)
                            ? $"Điều chỉnh kiểm kê kho sản phẩm {product.ProductName} ({variant.SKU}): {(delta > 0 ? "+" : "")}{delta}"
                            : note.Trim()
                    });
                    updatedCount++;
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["Success"] = updatedCount > 0
                    ? $"Đã cập nhật tồn kho ({updatedCount} biến thể) và ghi sổ kiểm kê InventoryTransactions!"
                    : "Không có thay đổi số lượng nào.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = $"Lỗi cập nhật tồn kho: {ex.Message}";
                return RedirectToAction(nameof(EditStock), new { id = ProductId });
            }
        }
    }
}
