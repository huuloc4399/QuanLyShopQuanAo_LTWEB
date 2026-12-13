using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<OrderController> _logger;

        public OrderController(ApplicationDbContext context, ILogger<OrderController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: /Order
        [HttpGet]
        public async Task<IActionResult> Index(string? status, string? keyword)
        {
            int? currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue)
            {
                return RedirectToAction("Login", "Account", new { returnUrl = Url.Action(nameof(Index)) });
            }

            var allUserOrders = await _context.Orders
                .Where(o => o.UserId == currentUserId.Value)
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .Include(o => o.Returns)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            // Đếm số lượng đơn theo từng nhóm trạng thái (đồng bộ cả trạng thái tiếng Anh mẫu trong SQL và tiếng Việt)
            ViewBag.CountAll = allUserOrders.Count;
            ViewBag.CountPending = allUserOrders.Count(o => NormalizeStatus(o.OrderStatus) == "Chờ xác nhận");
            ViewBag.CountConfirmed = allUserOrders.Count(o => NormalizeStatus(o.OrderStatus) == "Đã xác nhận");
            ViewBag.CountShipping = allUserOrders.Count(o => NormalizeStatus(o.OrderStatus) == "Đang giao");
            ViewBag.CountDelivered = allUserOrders.Count(o => NormalizeStatus(o.OrderStatus) == "Đã giao");
            ViewBag.CountCancelled = allUserOrders.Count(o => NormalizeStatus(o.OrderStatus) == "Đã hủy");

            IEnumerable<Order> filtered = allUserOrders;

            if (!string.IsNullOrWhiteSpace(status))
            {
                string targetStatus = status.Trim();
                filtered = filtered.Where(o => NormalizeStatus(o.OrderStatus) == targetStatus);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string k = keyword.Trim().ToLowerInvariant();
                filtered = filtered.Where(o =>
                    o.OrderCode.ToLowerInvariant().Contains(k) ||
                    o.ReceiverName.ToLowerInvariant().Contains(k) ||
                    o.ReceiverPhone.Contains(k) ||
                    o.OrderDetails.Any(d => (d.ProductNameSnapshot ?? string.Empty).ToLowerInvariant().Contains(k)));
            }

            ViewBag.Status = status;
            ViewBag.Keyword = keyword;

            return View(filtered.ToList());
        }

        // GET: /Order/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .Include(o => o.Shipments)
                .Include(o => o.Returns)
                    .ThenInclude(r => r.ReturnItems)
                        .ThenInclude(ri => ri.OrderDetail)
                .Include(o => o.StatusHistories)
                    .ThenInclude(h => h.ChangedByUser)
                .FirstOrDefaultAsync(o => o.OrderId == id.Value);

            if (order == null) return NotFound();

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            return View(order);
        }

        // POST: /Order/Cancel
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int orderId, string? reason)
        {
            var order = await _context.Orders
                .Include(o => o.Payments)
                .Include(o => o.Reservations)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order == null) return NotFound();

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            string normalized = NormalizeStatus(order.OrderStatus);
            if (normalized != "Chờ xác nhận")
            {
                TempData["ErrorMessage"] = "Chỉ có thể hủy đơn hàng khi đang ở trạng thái \"Chờ xác nhận\".";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            int? currentUserId = GetCurrentUserId();
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                string oldStatus = order.OrderStatus;

                // Giải phóng giữ tồn kho (nếu đang ACTIVE)
                foreach (var res in order.Reservations.Where(r => r.Status == "ACTIVE"))
                {
                    res.Status = "RELEASED";
                    res.ReleasedAt = DateTime.Now;
                }

                // Hoàn lượt voucher nếu đã giữ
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

                // Cập nhật các bản ghi payment còn PENDING sang CANCELLED
                foreach (var p in order.Payments.Where(p => p.Status == "PENDING"))
                {
                    p.Status = "CANCELLED";
                    p.UpdatedAt = DateTime.Now;
                }

                if (order.PaymentStatus != "Đã thanh toán")
                {
                    order.PaymentStatus = "Đã hủy";
                }

                order.OrderStatus = "Đã hủy";
                order.CancelledByUserId = currentUserId;
                order.CancelledAt = DateTime.Now;
                order.CancelReason = string.IsNullOrWhiteSpace(reason) ? "Khách hàng yêu cầu hủy đơn" : reason.Trim();
                order.UpdatedAt = DateTime.Now;

                _context.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = oldStatus,
                    ToStatus = "Đã hủy",
                    ChangedByUserId = currentUserId,
                    ChangedAt = DateTime.Now,
                    Note = $"Khách hàng hủy đơn hàng. Lý do: {order.CancelReason}"
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["SuccessMessage"] = $"Đã hủy đơn hàng {order.OrderCode} thành công.";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi khách hàng hủy đơn {OrderId}", orderId);
                TempData["ErrorMessage"] = "Không thể hủy đơn hàng lúc này. Vui lòng thử lại sau.";
            }

            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        // POST: /Order/RequestReturn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestReturn(int orderId, int[]? selectedOrderDetailIds, Dictionary<int, int>? returnQuantities, string? resolution, string? reason)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Returns)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order == null) return NotFound();

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            if (NormalizeStatus(order.OrderStatus) != "Đã giao")
            {
                TempData["ErrorMessage"] = "Chỉ có thể gửi yêu cầu đổi/trả cho đơn hàng đã giao thành công.";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            bool hasActiveReturn = order.Returns.Any(r => r.Status != "REJECTED" && r.Status != "CANCELLED");
            if (hasActiveReturn)
            {
                TempData["ErrorMessage"] = "Đơn hàng này đã có yêu cầu đổi/trả đang được xử lý.";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            string cleanReason = (reason ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanReason))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập lý do đổi/trả hàng.";
                return RedirectToAction(nameof(Details), new { id = orderId, openReturn = true });
            }

            if (cleanReason.Length > 500)
            {
                cleanReason = cleanReason[..500];
            }

            var selectedSet = (selectedOrderDetailIds ?? Array.Empty<int>()).ToHashSet();
            var itemsToReturn = new List<(OrderDetail Detail, int Qty)>();

            foreach (var detail in order.OrderDetails)
            {
                if (!selectedSet.Contains(detail.OrderDetailId)) continue;

                int qty = detail.Quantity;
                if (returnQuantities != null && returnQuantities.TryGetValue(detail.OrderDetailId, out int requestedQty))
                {
                    qty = Math.Clamp(requestedQty, 1, detail.Quantity);
                }

                itemsToReturn.Add((detail, qty));
            }

            if (!itemsToReturn.Any())
            {
                TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một sản phẩm để đổi/trả.";
                return RedirectToAction(nameof(Details), new { id = orderId, openReturn = true });
            }

            string normalizedResolution = string.Equals(resolution, "EXCHANGE", StringComparison.OrdinalIgnoreCase)
                ? "EXCHANGE"
                : "REFUND";

            decimal totalRefund = normalizedResolution == "REFUND"
                ? itemsToReturn.Sum(x => x.Detail.UnitPrice * x.Qty)
                : 0;

            int? currentUserId = GetCurrentUserId();
            string returnCode = $"RET-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var ret = new Return
                {
                    ReturnCode = returnCode,
                    OrderId = order.OrderId,
                    UserId = currentUserId,
                    Reason = cleanReason,
                    Status = "REQUESTED",
                    RequestedAt = DateTime.Now,
                    RefundAmount = totalRefund
                };
                _context.Returns.Add(ret);
                await _context.SaveChangesAsync();

                foreach (var (detail, qty) in itemsToReturn)
                {
                    _context.ReturnItems.Add(new ReturnItem
                    {
                        ReturnId = ret.ReturnId,
                        OrderDetailId = detail.OrderDetailId,
                        Quantity = qty,
                        Resolution = normalizedResolution,
                        RestockQuantity = 0,
                        RefundAmount = normalizedResolution == "REFUND" ? detail.UnitPrice * qty : 0,
                        Note = cleanReason
                    });
                }

                string actionLabel = normalizedResolution == "EXCHANGE" ? "đổi hàng" : "trả hàng & hoàn tiền";
                _context.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = order.OrderStatus,
                    ToStatus = order.OrderStatus,
                    ChangedByUserId = currentUserId,
                    ChangedAt = DateTime.Now,
                    Note = $"Khách hàng gửi yêu cầu {actionLabel} ({returnCode}): {cleanReason}"
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["SuccessMessage"] = $"Đã gửi yêu cầu {actionLabel} ({returnCode}) thành công! Shop sẽ liên hệ xác nhận trong thời gian sớm nhất.";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "Lỗi tạo yêu cầu đổi/trả cho đơn {OrderId}", orderId);
                TempData["ErrorMessage"] = "Không thể gửi yêu cầu đổi/trả lúc này. Vui lòng thử lại sau.";
            }

            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        // POST: /Order/CancelReturn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelReturn(int returnId, int orderId)
        {
            var ret = await _context.Returns
                .Include(r => r.Order)
                .FirstOrDefaultAsync(r => r.ReturnId == returnId && r.OrderId == orderId);

            if (ret == null || ret.Order == null) return NotFound();

            if (!CanAccessOrder(ret.Order))
            {
                return Forbid();
            }

            if (ret.Status != "REQUESTED")
            {
                TempData["ErrorMessage"] = "Chỉ có thể hủy yêu cầu đổi/trả khi đang chờ xử lý.";
                return RedirectToAction(nameof(Details), new { id = orderId });
            }

            ret.Status = "CANCELLED";
            _context.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = ret.Order.OrderStatus,
                ToStatus = ret.Order.OrderStatus,
                ChangedByUserId = GetCurrentUserId(),
                ChangedAt = DateTime.Now,
                Note = $"Khách hàng đã hủy yêu cầu đổi/trả ({ret.ReturnCode})."
            });

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã hủy yêu cầu đổi/trả ({ret.ReturnCode}).";
            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        public static string TranslateReturnStatus(string? status) => (status ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "REQUESTED" => "Chờ duyệt đổi/trả",
            "APPROVED" => "Đã duyệt đổi/trả",
            "REJECTED" => "Từ chối đổi/trả",
            "RECEIVED" => "Shop đã nhận hàng",
            "REFUNDING" => "Đang hoàn tiền",
            "COMPLETED" => "Hoàn tất đổi/trả",
            "CANCELLED" => "Đã hủy yêu cầu",
            _ => status ?? "Chờ duyệt"
        };

        public static string NormalizeStatus(string? status) => (status ?? string.Empty).Trim() switch
        {
            "PENDING_CONFIRMATION" or "Chờ xác nhận" => "Chờ xác nhận",
            "CONFIRMED" or "PACKING" or "Đã xác nhận" => "Đã xác nhận",
            "SHIPPING" or "Đang giao" => "Đang giao",
            "COMPLETED" or "Đã giao" => "Đã giao",
            "CANCELLED" or "Đã hủy" => "Đã hủy",
            var other => string.IsNullOrWhiteSpace(other) ? "Chờ xác nhận" : other
        };

        private bool CanAccessOrder(Order order)
        {
            if (User.IsInRole("Admin") || User.IsInRole("Staff"))
            {
                return true;
            }
            int? currentUserId = GetCurrentUserId();
            return currentUserId.HasValue && order.UserId == currentUserId.Value;
        }

        private int? GetCurrentUserId()
        {
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(uidStr, out int uid) ? uid : null;
        }
    }
}
