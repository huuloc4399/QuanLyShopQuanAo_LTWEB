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
    [RequirePermission("ORDER_MANAGE")]
    public class OrderManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OrderManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Admin/OrderManage
        public async Task<IActionResult> Index(string? status, string? keyword)
        {
            var query = _context.Orders
                .Include(o => o.User)
                .Include(o => o.Payments)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(o => o.OrderStatus == status);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim().ToLower();
                query = query.Where(o =>
                    o.OrderCode.ToLower().Contains(k) ||
                    o.ReceiverName.ToLower().Contains(k) ||
                    o.ReceiverPhone.Contains(k));
            }

            ViewBag.Status = status;
            ViewBag.Keyword = keyword;
            var orders = await query.OrderByDescending(o => o.OrderDate).ToListAsync();
            return View(orders);
        }

        // GET: /Admin/OrderManage/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.Coupon)
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .Include(o => o.Reservations)
                    .ThenInclude(r => r.Variant)
                .Include(o => o.StatusHistories)
                    .ThenInclude(h => h.ChangedByUser)
                .Include(o => o.Shipments)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null) return NotFound();

            return View(order);
        }

        // POST: /Admin/OrderManage/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int orderId, string newStatus, string? note)
        {
            var allowedStatuses = new HashSet<string>
            {
                "Chờ xác nhận", "Đã xác nhận", "Đang giao", "Đã giao", "Đã hủy"
            };

            if (!allowedStatuses.Contains(newStatus))
            {
                TempData["Error"] = "Trạng thái đơn hàng không hợp lệ!";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .Include(o => o.Reservations)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order == null) return NotFound();

            string oldStatus = order.OrderStatus;
            if (oldStatus == newStatus)
            {
                TempData["Error"] = $"Đơn hàng đã ở trạng thái \"{newStatus}\".";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            if (oldStatus == "Đã hủy" || oldStatus == "CANCELLED")
            {
                TempData["Error"] = "Đơn hàng đã hủy không thể chuyển sang trạng thái khác!";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            if ((oldStatus == "Đã giao" || oldStatus == "COMPLETED") && newStatus == "Đã hủy")
            {
                TempData["Error"] = "Đơn hàng đã giao hoàn tất không thể hủy trực tiếp!";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            int? currentUserId = GetCurrentUserId();

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (newStatus == "Đã xác nhận" || newStatus == "Đang giao" || newStatus == "Đã giao")
                {
                    // Tiêu thụ các reservation còn ACTIVE (chưa trừ bởi thanh toán online)
                    var activeReservations = await _context.InventoryReservations
                        .Where(r => r.OrderId == order.OrderId && r.Status == "ACTIVE")
                        .ToListAsync();

                    foreach (var res in activeReservations)
                    {
                        res.Status = "CONSUMED";

                        var variant = await _context.ProductVariants.FindAsync(res.VariantId);
                        if (variant != null)
                        {
                            variant.StockQuantity = Math.Max(0, variant.StockQuantity - res.Quantity);
                            variant.UpdatedAt = DateTime.Now;
                        }

                        var invTxKey = $"INV-SALE-{order.OrderCode}-{res.VariantId}";
                        if (!await _context.InventoryTransactions.AnyAsync(t => t.IdempotencyKey == invTxKey))
                        {
                            _context.InventoryTransactions.Add(new InventoryTransaction
                            {
                                VariantId = res.VariantId,
                                QuantityDelta = -res.Quantity,
                                TransactionType = "SALE_OUT",
                                SourceType = "ORDER_DETAIL",
                                SourceId = order.OrderId,
                                IdempotencyKey = invTxKey,
                                CreatedByUserId = currentUserId,
                                CreatedAt = DateTime.Now,
                                Note = $"Xuất kho khi Admin xác nhận đơn hàng {order.OrderCode}"
                            });
                        }
                    }

                    // Đánh dấu voucher đã dùng nếu đang RESERVED
                    var couponUsage = await _context.CouponUsages
                        .FirstOrDefaultAsync(cu => cu.OrderId == order.OrderId && cu.Status == "RESERVED");
                    if (couponUsage != null)
                    {
                        couponUsage.Status = "USED";
                        couponUsage.UsedAt = DateTime.Now;
                    }

                    if (newStatus == "Đã xác nhận" && order.ApprovedAt == null)
                    {
                        order.ApprovedAt = DateTime.Now;
                        order.ApprovedByUserId = currentUserId;
                    }

                    if (newStatus == "Đã giao" && order.PaymentMethod == "COD")
                    {
                        order.PaymentStatus = "Đã thanh toán";
                        var codPayment = order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
                        if (codPayment != null && codPayment.Status != "PAID")
                        {
                            codPayment.Status = "PAID";
                            codPayment.PaidAt = DateTime.Now;
                            codPayment.UpdatedAt = DateTime.Now;
                        }
                    }
                }
                else if (newStatus == "Đã hủy")
                {
                    var reservations = await _context.InventoryReservations
                        .Where(r => r.OrderId == order.OrderId && (r.Status == "ACTIVE" || r.Status == "CONSUMED"))
                        .ToListAsync();

                    foreach (var res in reservations)
                    {
                        bool wasConsumed = res.Status == "CONSUMED";
                        res.Status = "RELEASED";
                        res.ReleasedAt = DateTime.Now;

                        if (wasConsumed)
                        {
                            var variant = await _context.ProductVariants.FindAsync(res.VariantId);
                            if (variant != null)
                            {
                                variant.StockQuantity += res.Quantity;
                                variant.UpdatedAt = DateTime.Now;
                            }

                            _context.InventoryTransactions.Add(new InventoryTransaction
                            {
                                VariantId = res.VariantId,
                                QuantityDelta = res.Quantity,
                                TransactionType = "RETURN_IN",
                                SourceType = "ORDER_DETAIL",
                                SourceId = order.OrderId,
                                IdempotencyKey = $"INV-CANCEL-{order.OrderCode}-{res.VariantId}-{Guid.NewGuid():N}",
                                CreatedByUserId = currentUserId,
                                CreatedAt = DateTime.Now,
                                Note = $"Hoàn kho do hủy đơn hàng {order.OrderCode}"
                            });
                        }
                    }

                    var couponUsage = await _context.CouponUsages
                        .FirstOrDefaultAsync(cu => cu.OrderId == order.OrderId && (cu.Status == "RESERVED" || cu.Status == "USED"));
                    if (couponUsage != null)
                    {
                        couponUsage.Status = "RELEASED";
                        couponUsage.ReleasedAt = DateTime.Now;

                        var coupon = await _context.Coupons.FindAsync(couponUsage.CouponId);
                        if (coupon != null && coupon.UsedCount > 0)
                        {
                            coupon.UsedCount -= 1;
                        }
                    }

                    order.CancelledAt = DateTime.Now;
                    order.CancelledByUserId = currentUserId;
                    order.CancelReason = string.IsNullOrWhiteSpace(note) ? "Hủy bởi quản trị viên" : note.Trim();
                }

                order.OrderStatus = newStatus;
                order.UpdatedAt = DateTime.Now;

                _context.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = oldStatus,
                    ToStatus = newStatus,
                    ChangedByUserId = currentUserId,
                    ChangedAt = DateTime.Now,
                    Note = string.IsNullOrWhiteSpace(note)
                        ? $"Cập nhật trạng thái từ \"{oldStatus}\" sang \"{newStatus}\""
                        : note.Trim()
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["Success"] = $"Đã chuyển trạng thái đơn {order.OrderCode} sang \"{newStatus}\"!";
                return RedirectToAction(nameof(Details), new { id = order.OrderId });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = $"Lỗi cập nhật trạng thái đơn hàng: {ex.Message}";
                return RedirectToAction(nameof(Details), new { id = order.OrderId });
            }
        }

        private int? GetCurrentUserId()
        {
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(uidStr, out int uid) ? uid : null;
        }
    }
}
