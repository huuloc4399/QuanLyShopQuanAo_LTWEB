using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Security;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class ProductManageController : Controller
    {
        private readonly ApplicationDbContext _context;
        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif"
        };
        private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB

        public ProductManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Danh sách sản phẩm (hỗ trợ tìm kiếm, lọc trạng thái)
        [RequirePermission("PRODUCT_VIEW", "PRODUCT_MANAGE")]
        public async Task<IActionResult> Index(string? keyword, bool showInactive = false)
        {
            var query = _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants)
                .AsQueryable();

            if (!showInactive)
            {
                query = query.Where(p => p.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim().ToLower();
                query = query.Where(p => p.ProductName.ToLower().Contains(k) ||
                                         (p.ProductCode != null && p.ProductCode.ToLower().Contains(k)));
            }

            ViewBag.Keyword = keyword;
            ViewBag.ShowInactive = showInactive;
            var products = await query.OrderByDescending(p => p.ProductId).ToListAsync();
            return View(products);
        }

        // 2. GET: Thêm mới (Create)
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> Create()
        {
            await PopulateDropdownsAsync();
            return View(new Product { IsActive = true });
        }

        // POST: Thêm mới (Create)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> Create(Product product, IFormFile? imageFile, int? defaultSizeId, int? defaultColorId, int initialStock = 10)
        {
            ClearProductNavigationValidation();

            product.ProductName = (product.ProductName ?? string.Empty).Trim();
            product.ProductCode = string.IsNullOrWhiteSpace(product.ProductCode) ? null : product.ProductCode.Trim();

            if (product.Price < 0 || product.OriginalPrice < 0)
            {
                ModelState.AddModelError(nameof(Product.Price), "Giá sản phẩm không được âm!");
            }

            if (product.DiscountPercent.HasValue && (product.DiscountPercent < 0 || product.DiscountPercent > 100))
            {
                ModelState.AddModelError(nameof(Product.DiscountPercent), "Phần trăm giảm giá phải từ 0 đến 100!");
            }

            if (initialStock < 0)
            {
                ModelState.AddModelError(string.Empty, "Số lượng tồn ban đầu không được âm!");
            }

            if (!string.IsNullOrEmpty(product.ProductCode) &&
                await _context.Products.AnyAsync(p => p.ProductCode == product.ProductCode))
            {
                ModelState.AddModelError(nameof(Product.ProductCode), "Mã sản phẩm này đã tồn tại trong hệ thống!");
            }

            if (imageFile != null && imageFile.Length > 0)
            {
                var (ok, urlOrErr) = await SaveImageSafelyAsync(imageFile);
                if (!ok)
                {
                    ModelState.AddModelError(string.Empty, urlOrErr);
                }
                else
                {
                    product.MainImage = urlOrErr;
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateDropdownsAsync(product.CategoryId, defaultSizeId, defaultColorId);
                return View(product);
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                product.CreatedAt = DateTime.Now;
                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                // Tạo biến thể mặc định để sản phẩm có thể đặt mua ngay trên storefront
                int sizeId = defaultSizeId ?? await _context.Sizes.Select(s => s.SizeId).FirstOrDefaultAsync();
                int colorId = defaultColorId ?? await _context.Colors.Select(c => c.ColorId).FirstOrDefaultAsync();

                if (sizeId > 0 && colorId > 0)
                {
                    var skuBase = !string.IsNullOrEmpty(product.ProductCode) ? product.ProductCode : $"SP{product.ProductId}";
                    var sku = $"{skuBase}-S{sizeId}-C{colorId}";
                    if (await _context.ProductVariants.AnyAsync(v => v.SKU == sku))
                    {
                        sku = $"{sku}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
                    }

                    var variant = new ProductVariant
                    {
                        ProductId = product.ProductId,
                        SizeId = sizeId,
                        ColorId = colorId,
                        SKU = sku,
                        StockQuantity = Math.Max(0, initialStock),
                        IsActive = true,
                        UpdatedAt = DateTime.Now
                    };
                    _context.ProductVariants.Add(variant);
                    await _context.SaveChangesAsync();

                    if (initialStock > 0)
                    {
                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            VariantId = variant.VariantId,
                            QuantityDelta = initialStock,
                            TransactionType = "OPENING_BALANCE",
                            SourceType = "AUDIT",
                            SourceId = variant.VariantId,
                            IdempotencyKey = $"INIT-PROD-{variant.VariantId}-{Guid.NewGuid():N}",
                            CreatedByUserId = GetCurrentUserId(),
                            CreatedAt = DateTime.Now,
                            Note = $"Khởi tạo tồn kho khi thêm mới sản phẩm {product.ProductName}"
                        });
                        await _context.SaveChangesAsync();
                    }
                }

                await tx.CommitAsync();
                TempData["Success"] = $"Đã thêm sản phẩm \"{product.ProductName}\" thành công!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Không thể lưu sản phẩm: {ex.Message}");
                await PopulateDropdownsAsync(product.CategoryId, defaultSizeId, defaultColorId);
                return View(product);
            }
        }

        // 3. GET: Chi tiết (Details) + Quản lý biến thể
        [RequirePermission("PRODUCT_VIEW", "PRODUCT_MANAGE")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Size)
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Color)
                .FirstOrDefaultAsync(m => m.ProductId == id);

            if (product == null) return NotFound();

            ViewBag.Sizes = new SelectList(await _context.Sizes.OrderBy(s => s.SizeId).ToListAsync(), "SizeId", "SizeName");
            ViewBag.Colors = new SelectList(await _context.Colors.OrderBy(c => c.ColorId).ToListAsync(), "ColorId", "ColorName");
            return View(product);
        }

        // POST: Thêm biến thể mới cho sản phẩm
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> AddVariant(int productId, int sizeId, int colorId, string? sku, int stockQuantity)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return NotFound();

            if (stockQuantity < 0)
            {
                TempData["Error"] = "Số lượng tồn kho biến thể không được nhỏ hơn 0!";
                return RedirectToAction(nameof(Details), new { id = productId });
            }

            if (await _context.ProductVariants.AnyAsync(v => v.ProductId == productId && v.SizeId == sizeId && v.ColorId == colorId))
            {
                TempData["Error"] = "Biến thể Size & Màu này của sản phẩm đã tồn tại!";
                return RedirectToAction(nameof(Details), new { id = productId });
            }

            var finalSku = string.IsNullOrWhiteSpace(sku)
                ? $"{(product.ProductCode ?? $"SP{product.ProductId}")}-S{sizeId}-C{colorId}"
                : sku.Trim().ToUpperInvariant();

            if (await _context.ProductVariants.AnyAsync(v => v.SKU == finalSku))
            {
                TempData["Error"] = $"Mã SKU '{finalSku}' đã tồn tại!";
                return RedirectToAction(nameof(Details), new { id = productId });
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            var variant = new ProductVariant
            {
                ProductId = productId,
                SizeId = sizeId,
                ColorId = colorId,
                SKU = finalSku,
                StockQuantity = stockQuantity,
                IsActive = true,
                UpdatedAt = DateTime.Now
            };
            _context.ProductVariants.Add(variant);
            await _context.SaveChangesAsync();

            if (stockQuantity > 0)
            {
                _context.InventoryTransactions.Add(new InventoryTransaction
                {
                    VariantId = variant.VariantId,
                    QuantityDelta = stockQuantity,
                    TransactionType = "OPENING_BALANCE",
                    SourceType = "AUDIT",
                    SourceId = variant.VariantId,
                    IdempotencyKey = $"ADD-VAR-{variant.VariantId}-{Guid.NewGuid():N}",
                    CreatedByUserId = GetCurrentUserId(),
                    CreatedAt = DateTime.Now,
                    Note = $"Thêm biến thể mới {finalSku} cho sản phẩm {product.ProductName}"
                });
                await _context.SaveChangesAsync();
            }

            await tx.CommitAsync();
            TempData["Success"] = $"Đã thêm biến thể {finalSku} thành công!";
            return RedirectToAction(nameof(Details), new { id = productId });
        }

        // 4. GET: Sửa (Edit)
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var product = await _context.Products.FindAsync(id);
            if (product == null) return NotFound();

            await PopulateDropdownsAsync(product.CategoryId);
            return View(product);
        }

        // POST: Sửa (Edit)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> Edit(int id, Product product, IFormFile? imageFile)
        {
            if (id != product.ProductId) return NotFound();

            ClearProductNavigationValidation();

            var existingProduct = await _context.Products.FirstOrDefaultAsync(p => p.ProductId == id);
            if (existingProduct == null) return NotFound();

            product.ProductName = (product.ProductName ?? string.Empty).Trim();
            product.ProductCode = string.IsNullOrWhiteSpace(product.ProductCode) ? null : product.ProductCode.Trim();

            if (product.Price < 0 || product.OriginalPrice < 0)
            {
                ModelState.AddModelError(nameof(Product.Price), "Giá sản phẩm không được âm!");
            }

            if (product.DiscountPercent.HasValue && (product.DiscountPercent < 0 || product.DiscountPercent > 100))
            {
                ModelState.AddModelError(nameof(Product.DiscountPercent), "Phần trăm giảm giá phải từ 0 đến 100!");
            }

            if (!string.IsNullOrEmpty(product.ProductCode) &&
                await _context.Products.AnyAsync(p => p.ProductCode == product.ProductCode && p.ProductId != id))
            {
                ModelState.AddModelError(nameof(Product.ProductCode), "Mã sản phẩm này đã được sử dụng cho sản phẩm khác!");
            }

            if (imageFile != null && imageFile.Length > 0)
            {
                var (ok, urlOrErr) = await SaveImageSafelyAsync(imageFile);
                if (!ok)
                {
                    ModelState.AddModelError(string.Empty, urlOrErr);
                }
                else
                {
                    existingProduct.MainImage = urlOrErr;
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateDropdownsAsync(product.CategoryId);
                product.CreatedAt = existingProduct.CreatedAt;
                product.MainImage = existingProduct.MainImage;
                return View(product);
            }

            // Bảo toàn CreatedAt và cập nhật các trường hợp lệ
            existingProduct.CategoryId = product.CategoryId;
            existingProduct.ProductName = product.ProductName;
            existingProduct.ProductCode = product.ProductCode;
            existingProduct.Description = product.Description;
            existingProduct.OriginalPrice = product.OriginalPrice;
            existingProduct.Price = product.Price;
            existingProduct.DiscountPercent = product.DiscountPercent;
            existingProduct.IsFeatured = product.IsFeatured;
            existingProduct.IsActive = product.IsActive;
            existingProduct.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Đã cập nhật sản phẩm \"{existingProduct.ProductName}\"!";
            return RedirectToAction(nameof(Index));
        }

        // 5. GET: Xác nhận xóa mềm
        [HttpGet]
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(m => m.ProductId == id);

            if (product == null) return NotFound();

            return View(product);
        }

        // POST: Thực hiện xóa mềm
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [RequirePermission("PRODUCT_MANAGE")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product != null)
            {
                product.IsActive = false;
                product.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã ẩn/ngừng kinh doanh sản phẩm \"{product.ProductName}\".";
            }
            return RedirectToAction(nameof(Index));
        }

        private void ClearProductNavigationValidation()
        {
            ModelState.Remove(nameof(Product.Category));
            ModelState.Remove(nameof(Product.Variants));
            ModelState.Remove(nameof(Product.Reviews));
            ModelState.Remove(nameof(Product.Images));
        }

        private async Task PopulateDropdownsAsync(int? selectedCategoryId = null, int? selectedSizeId = null, int? selectedColorId = null)
        {
            var categories = await _context.Categories.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToListAsync();
            ViewBag.CategoryId = new SelectList(categories, "CategoryId", "CategoryName", selectedCategoryId);

            var sizes = await _context.Sizes.OrderBy(s => s.SizeId).ToListAsync();
            ViewBag.DefaultSizeId = new SelectList(sizes, "SizeId", "SizeName", selectedSizeId);

            var colors = await _context.Colors.OrderBy(c => c.ColorId).ToListAsync();
            ViewBag.DefaultColorId = new SelectList(colors, "ColorId", "ColorName", selectedColorId);
        }

        private static async Task<(bool Ok, string Result)> SaveImageSafelyAsync(IFormFile imageFile)
        {
            if (imageFile.Length > MaxImageBytes)
            {
                return (false, "Dung lượng ảnh vượt quá giới hạn cho phép (tối đa 5 MB).");
            }

            var ext = Path.GetExtension(imageFile.FileName);
            if (string.IsNullOrEmpty(ext) || !AllowedImageExtensions.Contains(ext))
            {
                return (false, "Chỉ chấp nhận tệp ảnh định dạng .jpg, .jpeg, .png, .webp hoặc .gif!");
            }

            string fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
            string uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "products");
            Directory.CreateDirectory(uploadDir);
            string uploadPath = Path.Combine(uploadDir, fileName);

            using (var stream = new FileStream(uploadPath, FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            return (true, $"/images/products/{fileName}");
        }

        private int? GetCurrentUserId()
        {
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(uidStr, out int uid) ? uid : null;
        }
    }
}
