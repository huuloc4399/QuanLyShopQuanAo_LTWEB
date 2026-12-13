using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Controllers;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Security;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    [RequirePermission("ORDER_MANAGE")]
    public class ReturnManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReturnManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Admin/ReturnManage
        public async Task<IActionResult> Index(string? status, string? keyword)
        {
            var query = _context.Returns
                .Include(r => r.Order)
                .Include(r => r.User)
                .Include(r => r.ReturnItems)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = status.Trim().ToUpperInvariant();
                query = query.Where(r => r.Status == st);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim().ToLower();
                query = query.Where(r =>
                    r.ReturnCode.ToLower().Contains(k) ||
                    (r.Order != null && (
                        r.Order.OrderCode.ToLower().Contains(k) ||
                        r.Order.ReceiverName.ToLower().Contains(k) ||
                        r.Order.ReceiverPhone.Contains(k))) ||
                    r.Reason.ToLower().Contains(k));
            }

            ViewBag.Status = status;
            ViewBag.Keyword = keyword;
            var returns = await query.OrderByDescending(r => r.RequestedAt).ToListAsync();
            return View(returns);
        }

        // GET: /Admin/ReturnManage/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var ret = await _context.Returns
                .Include(r => r.Order)
                    .ThenInclude(o => o!.Payments)
                .Include(r => r.User)
                .Include(r => r.ApprovedByUser)
                .Include(r => r.ReturnItems)
                    .ThenInclude(ri => ri.OrderDetail)
                .FirstOrDefaultAsync(r => r.ReturnId == id.Value);

            if (ret == null) return NotFound();

            return View(ret);
        }

        // POST: /Admin/ReturnManage/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int returnId, string newStatus, string? note)
        {
            var allowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "APPROVED", "REJECTED", "RECEIVED", "REFUNDING", "COMPLETED"
            };

            string targetStatus = (newStatus ?? string.Empty).Trim().ToUpperInvariant();
            if (!allowedStatuses.Contains(targetStatus))
            {
                TempData["Error"] = "Trạng thái yêu cầu đổi/trả không hợp lệ!";
                return RedirectToAction(nameof(Details), new { id = returnId });
            }

            var ret = await _context.Returns
                .Include(r => r.Order)
                    .ThenInclude(o => o!.Payments)
                .Include(r => r.ReturnItems)
                    .ThenInclude(ri => ri.OrderDetail)
                .FirstOrDefaultAsync(r => r.ReturnId == returnId);

            if (ret == null || ret.Order == null) return NotFound();

            if (ret.Status == "COMPLETED" || ret.Status == "REJECTED" || ret.Status == "CANCELLED")
            {
                TempData["Error"] = $"Yêu cầu đang ở trạng thái cuối ({OrderController.TranslateReturnStatus(ret.Status)}), không thể cập nhật thêm!";
                return RedirectToAction(nameof(Details), new { id = returnId });
            }

            int? currentUserId = GetCurrentUserId();
            string oldLabel = OrderController.TranslateReturnStatus(ret.Status);
            string newLabel = OrderController.TranslateReturnStatus(targetStatus);

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                ret.Status = targetStatus;

                if (targetStatus == "APPROVED" && ret.ApprovedAt == null)
                {
                    ret.ApprovedAt = DateTime.Now;
                    ret.ApprovedByUserId = currentUserId;
                }
                else if (targetStatus == "REJECTED")
                {
                    ret.ApprovedAt ??= DateTime.Now;
                    ret.ApprovedByUserId ??= currentUserId;
                }
                else if (targetStatus == "RECEIVED" && ret.ReceivedAt == null)
                {
                    ret.ReceivedAt = DateTime.Now;
                }
                else if (targetStatus == "COMPLETED")
                {
                    ret.ApprovedAt ??= DateTime.Now;
                    ret.ApprovedByUserId ??= currentUserId;
                    ret.ReceivedAt ??= DateTime.Now;
                    ret.CompletedAt = DateTime.Now;

                    // Nhập hoàn kho cho các sản phẩm trả hàng (REFUND) chưa nhập lại
                    foreach (var ri in ret.ReturnItems)
                    {
                        if (ri.OrderDetail == null || ri.RestockQuantity > 0) continue;

                        if (ri.Resolution == "REFUND")
                        {
                            var variant = await _context.ProductVariants.FindAsync(ri.OrderDetail.VariantId);
                            if (variant != null)
                            {
                                variant.StockQuantity += ri.Quantity;
                                variant.UpdatedAt = DateTime.Now;
                            }

                            ri.RestockQuantity = ri.Quantity;
                            var invKey = $"INV-RET-{ret.ReturnCode}-{ri.ReturnItemId}";
                            if (!await _context.InventoryTransactions.AnyAsync(t => t.IdempotencyKey == invKey))
                            {
                                _context.InventoryTransactions.Add(new InventoryTransaction
                                {
                                    VariantId = ri.OrderDetail.VariantId,
                                    QuantityDelta = ri.Quantity,
                                    TransactionType = "RETURN_IN",
                                    SourceType = "RETURN_ITEM",
                                    SourceId = ri.ReturnItemId,
                                    IdempotencyKey = invKey,
                                    CreatedByUserId = currentUserId,
                                    CreatedAt = DateTime.Now,
                                    Note = $"Hoàn kho từ yêu cầu trả hàng {ret.ReturnCode} (Đơn {ret.Order.OrderCode})"
                                });
                            }
                        }
                    }

                    // Cập nhật thông tin hoàn tiền trên bản ghi Payment nếu có hoàn tiền
                    if (ret.RefundAmount > 0)
                    {
                        var latestPayment = ret.Order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
                        if (latestPayment != null)
                        {
                            latestPayment.RefundedAmount = Math.Min(latestPayment.Amount, latestPayment.RefundedAmount + ret.RefundAmount);
                            latestPayment.Status = latestPayment.RefundedAmount >= latestPayment.Amount ? "REFUNDED" : "PARTIALLY_REFUNDED";
                            latestPayment.UpdatedAt = DateTime.Now;
                        }

                        if (ret.RefundAmount >= ret.Order.TotalAmount)
                        {
                            ret.Order.PaymentStatus = "Đã hoàn tiền";
                        }
                    }
                }

                string cleanNote = string.IsNullOrWhiteSpace(note)
                    ? $"Cập nhật yêu cầu đổi/trả {ret.ReturnCode}: \"{oldLabel}\" → \"{newLabel}\""
                    : $"Yêu cầu đổi/trả {ret.ReturnCode} ({newLabel}): {note.Trim()}";

                _context.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = ret.OrderId,
                    FromStatus = ret.Order.OrderStatus,
                    ToStatus = ret.Order.OrderStatus,
                    ChangedByUserId = currentUserId,
                    ChangedAt = DateTime.Now,
                    Note = cleanNote
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["Success"] = $"Đã cập nhật yêu cầu {ret.ReturnCode} sang trạng thái \"{newLabel}\"!";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["Error"] = $"Lỗi cập nhật yêu cầu đổi/trả: {ex.Message}";
            }

            return RedirectToAction(nameof(Details), new { id = returnId });
        }

        private int? GetCurrentUserId()
        {
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(uidStr, out int uid) ? uid : null;
        }
    }
}
