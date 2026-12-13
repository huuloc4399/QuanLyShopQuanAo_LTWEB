using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Payment;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Controllers
{
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IVNPayService _vnPayService;
        private readonly IMoMoService _moMoService;
        private readonly ILogger<PaymentController> _logger;

        public PaymentController(
            ApplicationDbContext context,
            IVNPayService vnPayService,
            IMoMoService moMoService,
            ILogger<PaymentController> logger)
        {
            _context = context;
            _vnPayService = vnPayService;
            _moMoService = moMoService;
            _logger = logger;
        }

        // ====================================================================
        // CỔNG SANDBOX MÔ PHỎNG NỘI BỘ (CHỈ HOẠT ĐỘNG KHI CHƯA CẤU HÌNH KHÓA THẬT)
        // ====================================================================

        // GET: /Payment/VNPayMock
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> VNPayMock(string orderCode, long? paymentId)
        {
            if (!_vnPayService.IsDemoMode)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Cổng VNPay đang ở chế độ Sandbox thật, không hỗ trợ mô phỏng nội bộ." });
            }

            if (string.IsNullOrWhiteSpace(orderCode))
            {
                return RedirectToAction("Index", "Home");
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = $"Không tìm thấy đơn hàng {orderCode}!" });
            }

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            if (order.PaymentStatus == "Đã thanh toán")
            {
                return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
            }

            if (order.OrderStatus == "Đã hủy" || order.OrderStatus == "CANCELLED")
            {
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = "Đơn hàng đã bị hủy, không thể thanh toán." });
            }

            var payment = (paymentId.HasValue ? order.Payments.FirstOrDefault(p => p.PaymentId == paymentId.Value) : null)
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

            ViewBag.PaymentId = payment?.PaymentId ?? 0;
            return View(order);
        }

        // POST: /Payment/ConfirmVNPayMock
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmVNPayMock(string orderCode, long? paymentId, string actionType, string? bankCode)
        {
            if (!_vnPayService.IsDemoMode)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Cổng VNPay mô phỏng hiện đang tắt." });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Không tìm thấy đơn hàng!" });
            }

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            var payment = (paymentId.HasValue ? order.Payments.FirstOrDefault(p => p.PaymentId == paymentId.Value) : null)
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault()
                          ?? new Models.Payment { OrderId = order.OrderId, PaymentMethod = "VNPAY", Amount = order.TotalAmount };

            bool isSuccess = string.Equals(actionType, "success", StringComparison.OrdinalIgnoreCase);
            var callbackUrl = _vnPayService.CreateMockCallbackUrl(order, payment, isSuccess, bankCode ?? "VNPAYQR", HttpContext);
            return Redirect(callbackUrl);
        }

        // GET: /Payment/MoMoMock
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> MoMoMock(string orderCode, long? paymentId)
        {
            if (!_moMoService.IsDemoMode)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Cổng MoMo đang ở chế độ Sandbox thật, không hỗ trợ mô phỏng nội bộ." });
            }

            if (string.IsNullOrWhiteSpace(orderCode))
            {
                return RedirectToAction("Index", "Home");
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = $"Không tìm thấy đơn hàng {orderCode}!" });
            }

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            if (order.PaymentStatus == "Đã thanh toán")
            {
                return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
            }

            if (order.OrderStatus == "Đã hủy" || order.OrderStatus == "CANCELLED")
            {
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = "Đơn hàng đã bị hủy, không thể thanh toán." });
            }

            var payment = (paymentId.HasValue ? order.Payments.FirstOrDefault(p => p.PaymentId == paymentId.Value) : null)
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

            ViewBag.PaymentId = payment?.PaymentId ?? 0;
            return View(order);
        }

        // POST: /Payment/ConfirmMoMoMock
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmMoMoMock(string orderCode, long? paymentId, string actionType)
        {
            if (!_moMoService.IsDemoMode)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Cổng MoMo mô phỏng hiện đang tắt." });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Không tìm thấy đơn hàng!" });
            }

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            var payment = (paymentId.HasValue ? order.Payments.FirstOrDefault(p => p.PaymentId == paymentId.Value) : null)
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault()
                          ?? new Models.Payment { OrderId = order.OrderId, PaymentMethod = "MOMO", Amount = order.TotalAmount };

            bool isSuccess = string.Equals(actionType, "success", StringComparison.OrdinalIgnoreCase);
            var callbackUrl = _moMoService.CreateMockCallbackUrl(order, payment, isSuccess, HttpContext);
            return Redirect(callbackUrl);
        }

        // ====================================================================
        // VNPAY CALLBACK & IPN
        // ====================================================================

        // GET: /Payment/VNPayCallback (Người dùng được chuyển hướng về trình duyệt)
        [HttpGet]
        public async Task<IActionResult> VNPayCallback()
        {
            _logger.LogInformation("Nhận VNPay Callback cho đơn {OrderCode}", Request.Query["vnp_TxnRef"].ToString());

            var result = _vnPayService.ProcessCallback(Request.Query);

            if (!result.IsValidSignature)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = result.Message });
            }

            if (string.IsNullOrWhiteSpace(result.OrderCode))
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Không xác định được mã đơn hàng từ phản hồi VNPay!" });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == result.OrderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = $"Không tìm thấy đơn hàng {result.OrderCode} trong hệ thống!" });
            }

            if (result.IsSuccess && Math.Abs(order.TotalAmount - result.Amount) > 1.0m)
            {
                _logger.LogWarning("VNPay Callback: Số tiền không khớp! Đơn: {Expected}, Nhận: {Actual}", order.TotalAmount, result.Amount);
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = "Số tiền thanh toán từ VNPay không khớp với đơn hàng!" });
            }

            if (!result.IsSuccess)
            {
                await ProcessPaymentFailureAsync(order, "VNPAY", result.TransactionId, result.Message);
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = result.Message });
            }

            await ProcessPaymentSuccessAsync(order, "VNPAY", result.TransactionId, result.BankCode);

            TempData["SuccessMessage"] = "Thanh toán qua cổng VNPay thành công!";
            return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
        }

        // GET & POST: /Payment/VNPayIpn (Server-to-Server Instant Payment Notification)
        [HttpGet]
        [HttpPost]
        public async Task<IActionResult> VNPayIpn()
        {
            _logger.LogInformation("Nhận VNPay IPN webhook cho đơn {OrderCode}", Request.Query["vnp_TxnRef"].ToString());

            var result = _vnPayService.ProcessIpn(Request.Query);

            if (!result.IsValidSignature)
            {
                _logger.LogWarning("VNPay IPN: Chữ ký không hợp lệ!");
                return Json(new VNPayIpnResponse { RspCode = "97", Message = "Invalid Checksum" });
            }

            if (string.IsNullOrWhiteSpace(result.OrderCode))
            {
                return Json(new VNPayIpnResponse { RspCode = "01", Message = "Order not found" });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == result.OrderCode);

            if (order == null)
            {
                _logger.LogWarning("VNPay IPN: Không tìm thấy đơn hàng {OrderCode}", result.OrderCode);
                return Json(new VNPayIpnResponse { RspCode = "01", Message = "Order not found" });
            }

            if (Math.Abs(order.TotalAmount - result.Amount) > 1.0m)
            {
                _logger.LogWarning("VNPay IPN: Số tiền không khớp! Đơn: {Expected}, Nhận: {Actual}",
                    order.TotalAmount, result.Amount);
                return Json(new VNPayIpnResponse { RspCode = "04", Message = "Invalid amount" });
            }

            var payment = order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault(p => p.PaymentMethod == "VNPAY")
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

            if (order.PaymentStatus == "Đã thanh toán" || (payment != null && payment.Status == "PAID"))
            {
                _logger.LogInformation("VNPay IPN: Đơn hàng {OrderCode} đã được xác nhận thanh toán trước đó (Idempotent).", order.OrderCode);
                return Json(new VNPayIpnResponse { RspCode = "02", Message = "Order already confirmed" });
            }

            if (result.IsSuccess)
            {
                await ProcessPaymentSuccessAsync(order, "VNPAY", result.TransactionId, result.BankCode);
                return Json(new VNPayIpnResponse { RspCode = "00", Message = "Confirm Success" });
            }
            else
            {
                await ProcessPaymentFailureAsync(order, "VNPAY", result.TransactionId, result.Message);
                return Json(new VNPayIpnResponse { RspCode = "00", Message = "Confirm Success" });
            }
        }

        // ====================================================================
        // MOMO CALLBACK & IPN
        // ====================================================================

        // GET: /Payment/MoMoCallback (Người dùng được chuyển hướng về trình duyệt)
        [HttpGet]
        public async Task<IActionResult> MoMoCallback()
        {
            _logger.LogInformation("Nhận MoMo Callback cho đơn {OrderCode}", Request.Query["orderId"].ToString());

            var result = _moMoService.ProcessCallback(Request.Query);

            if (!result.IsValidSignature)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = result.Message });
            }

            if (string.IsNullOrWhiteSpace(result.OrderCode))
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = "Không xác định được mã đơn hàng từ MoMo!" });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == result.OrderCode);

            if (order == null)
            {
                return RedirectToAction(nameof(PaymentFailed), new { message = $"Không tìm thấy đơn hàng {result.OrderCode}!" });
            }

            if (result.IsSuccess && Math.Abs(order.TotalAmount - result.Amount) > 1.0m)
            {
                _logger.LogWarning("MoMo Callback: Số tiền không khớp! Đơn: {Expected}, Nhận: {Actual}", order.TotalAmount, result.Amount);
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = "Số tiền thanh toán từ MoMo không khớp với đơn hàng!" });
            }

            if (!result.IsSuccess)
            {
                await ProcessPaymentFailureAsync(order, "MOMO", result.TransactionId, result.Message);
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = result.Message });
            }

            await ProcessPaymentSuccessAsync(order, "MOMO", result.TransactionId, "Ví MoMo");

            TempData["SuccessMessage"] = "Thanh toán qua Ví MoMo thành công!";
            return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
        }

        // POST: /Payment/MoMoIpn (Webhook server-to-server từ MoMo)
        [HttpPost]
        public async Task<IActionResult> MoMoIpn([FromBody] MoMoIpnRequest? request)
        {
            if (request == null)
            {
                return BadRequest(new MoMoIpnResponse { ResultCode = 99, Message = "Invalid request body" });
            }

            _logger.LogInformation("Nhận MoMo IPN webhook cho đơn hàng {OrderId}, mã GD: {TransId}",
                request.OrderId, request.TransId);

            var result = _moMoService.ProcessIpn(request);

            if (!result.IsValidSignature)
            {
                _logger.LogWarning("MoMo IPN: Chữ ký không hợp lệ!");
                return BadRequest(new MoMoIpnResponse { ResultCode = 97, Message = "Invalid signature" });
            }

            if (string.IsNullOrWhiteSpace(result.OrderCode))
            {
                return NotFound(new MoMoIpnResponse { ResultCode = 1, Message = "Order not found" });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderCode == result.OrderCode);

            if (order == null)
            {
                _logger.LogWarning("MoMo IPN: Không tìm thấy đơn hàng {OrderCode}", result.OrderCode);
                return NotFound(new MoMoIpnResponse { ResultCode = 1, Message = "Order not found" });
            }

            if (Math.Abs(order.TotalAmount - result.Amount) > 1.0m)
            {
                _logger.LogWarning("MoMo IPN: Số tiền không khớp! Đơn: {Expected}, Nhận: {Actual}",
                    order.TotalAmount, result.Amount);
                return BadRequest(new MoMoIpnResponse { ResultCode = 4, Message = "Invalid amount" });
            }

            var payment = order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault(p => p.PaymentMethod == "MOMO")
                          ?? order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

            if (order.PaymentStatus == "Đã thanh toán" || (payment != null && payment.Status == "PAID"))
            {
                _logger.LogInformation("MoMo IPN: Đơn hàng {OrderCode} đã thanh toán trước đó (Idempotent).", order.OrderCode);
                return Ok(new MoMoIpnResponse { ResultCode = 0, Message = "Order already confirmed" });
            }

            if (result.IsSuccess)
            {
                await ProcessPaymentSuccessAsync(order, "MOMO", result.TransactionId, "Ví MoMo");
                return Ok(new MoMoIpnResponse { ResultCode = 0, Message = "Confirm Success" });
            }
            else
            {
                await ProcessPaymentFailureAsync(order, "MOMO", result.TransactionId, result.Message);
                return Ok(new MoMoIpnResponse { ResultCode = 0, Message = "Acknowledged" });
            }
        }

        // ====================================================================
        // THỬ LẠI HOẶC THAY ĐỔI PHƯƠNG THỨC THANH TOÁN
        // ====================================================================

        // POST: /Payment/RetryPayment
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RetryPayment(int orderId, string paymentMethod)
        {
            var normalizedMethod = (paymentMethod ?? "COD").Trim().ToUpperInvariant();
            if (normalizedMethod != "COD" && normalizedMethod != "VNPAY" && normalizedMethod != "MOMO")
            {
                TempData["ErrorMessage"] = "Phương thức thanh toán không hợp lệ!";
                return RedirectToAction(nameof(PaymentFailed), new { orderId, message = "Phương thức thanh toán không hợp lệ!" });
            }

            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng!";
                return RedirectToAction("Index", "Home");
            }

            if (!CanAccessOrder(order))
            {
                return Forbid();
            }

            if (order.OrderStatus == "Đã hủy" || order.OrderStatus == "CANCELLED")
            {
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = "Đơn hàng đã bị hủy, không thể thanh toán lại." });
            }

            if (order.PaymentStatus == "Đã thanh toán")
            {
                TempData["SuccessMessage"] = "Đơn hàng này đã được thanh toán thành công!";
                return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
            }

            order.PaymentMethod = normalizedMethod;
            order.PaymentStatus = normalizedMethod == "COD" ? "Chưa thanh toán" : "Chờ thanh toán";
            order.UpdatedAt = DateTime.Now;

            // Tạo bản ghi Payment mới cho mỗi lần thử lại để sinh mã giao dịch duy nhất cho cổng VNPay / MoMo
            var payment = new Models.Payment
            {
                OrderId = order.OrderId,
                PaymentMethod = normalizedMethod,
                Amount = order.TotalAmount,
                Status = "PENDING",
                IdempotencyKey = $"PAY-{order.OrderCode}-{Guid.NewGuid():N}",
                RefundedAmount = 0,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            if (normalizedMethod == "COD")
            {
                TempData["SuccessMessage"] = "Đã chuyển phương thức thanh toán sang nhận hàng trả tiền (COD).";
                return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
            }
            else if (normalizedMethod == "VNPAY")
            {
                var payUrl = _vnPayService.CreatePaymentUrl(order, payment, HttpContext);
                return Redirect(payUrl);
            }
            else if (normalizedMethod == "MOMO")
            {
                var momoRes = await _moMoService.CreatePaymentAsync(order, payment, HttpContext);
                if (momoRes.Success && !string.IsNullOrEmpty(momoRes.PayUrl))
                {
                    return Redirect(momoRes.PayUrl);
                }
                TempData["ErrorMessage"] = $"Không thể mở cổng MoMo: {momoRes.Message}";
                return RedirectToAction(nameof(PaymentFailed), new { orderId = order.OrderId, message = momoRes.Message });
            }

            return RedirectToAction("OrderSuccess", "Cart", new { id = order.OrderId });
        }

        // GET: /Payment/PaymentFailed
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> PaymentFailed(int? orderId, string? message)
        {
            ViewBag.ErrorMessage = message ?? "Giao dịch không thành công hoặc bị gián đoạn.";

            if (orderId.HasValue)
            {
                var order = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(o => o.OrderId == orderId.Value);

                if (order != null)
                {
                    if (!CanAccessOrder(order))
                    {
                        return Forbid();
                    }
                    return View(order);
                }
            }

            return View(null as Order);
        }

        private bool CanAccessOrder(Order order)
        {
            if (User.IsInRole("Admin") || User.IsInRole("Staff"))
            {
                return true;
            }
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(uidStr, out int currentUserId) && order.UserId == currentUserId;
        }

        // ====================================================================
        // PRIVATE IDEMPOTENT TRANSACTION HELPERS
        // ====================================================================

        private async Task ProcessPaymentSuccessAsync(Order order, string method, string transactionId, string? bankCode)
        {
            // Chống xử lý lặp hoặc ghi đè đơn đã thanh toán / đã giao / đã hủy
            if (order.PaymentStatus == "Đã thanh toán"
                || order.OrderStatus == "Đã hủy"
                || order.OrderStatus == "CANCELLED"
                || order.OrderStatus == "Đã giao"
                || order.OrderStatus == "COMPLETED")
            {
                _logger.LogInformation("Bỏ qua cập nhật PAID cho đơn {OrderCode} vì đang ở trạng thái {OrderStatus}/{PaymentStatus}.",
                    order.OrderCode, order.OrderStatus, order.PaymentStatus);
                return;
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var payment = order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
                if (payment == null)
                {
                    payment = new Models.Payment
                    {
                        OrderId = order.OrderId,
                        PaymentMethod = method,
                        Amount = order.TotalAmount,
                        Status = "PAID",
                        GatewayTransactionId = transactionId,
                        IdempotencyKey = $"PAY-{order.OrderCode}-{Guid.NewGuid():N}",
                        PaidAt = DateTime.Now,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };
                    _context.Payments.Add(payment);
                }
                else
                {
                    payment.Status = "PAID";
                    payment.PaymentMethod = method;
                    payment.GatewayTransactionId = transactionId;
                    payment.PaidAt = DateTime.Now;
                    payment.UpdatedAt = DateTime.Now;
                }

                var previousOrderStatus = order.OrderStatus;
                order.PaymentMethod = method;
                order.PaymentStatus = "Đã thanh toán";
                order.OrderStatus = "Đã xác nhận";
                order.UpdatedAt = DateTime.Now;

                var reservations = await _context.InventoryReservations
                    .Where(r => r.OrderId == order.OrderId && r.Status == "ACTIVE")
                    .ToListAsync();

                foreach (var res in reservations)
                {
                    res.Status = "CONSUMED";

                    var variant = await _context.ProductVariants.FindAsync(res.VariantId);
                    if (variant != null)
                    {
                        variant.StockQuantity = Math.Max(0, variant.StockQuantity - res.Quantity);
                        variant.UpdatedAt = DateTime.Now;
                    }

                    var invTxKey = $"INV-SALE-{order.OrderCode}-{res.VariantId}";
                    var existsInvTx = await _context.InventoryTransactions.AnyAsync(it => it.IdempotencyKey == invTxKey);
                    if (!existsInvTx)
                    {
                        var invTx = new InventoryTransaction
                        {
                            VariantId = res.VariantId,
                            QuantityDelta = -res.Quantity,
                            TransactionType = "SALE_OUT",
                            SourceType = "ORDER_DETAIL",
                            SourceId = order.OrderId,
                            IdempotencyKey = invTxKey,
                            CreatedByUserId = order.UserId,
                            CreatedAt = DateTime.Now,
                            Note = $"Xuất kho hoàn tất thanh toán trực tuyến qua {method} cho đơn hàng {order.OrderCode}"
                        };
                        _context.InventoryTransactions.Add(invTx);
                    }
                }

                var couponUsage = await _context.CouponUsages
                    .FirstOrDefaultAsync(cu => cu.OrderId == order.OrderId && cu.Status == "RESERVED");
                if (couponUsage != null)
                {
                    couponUsage.Status = "USED";
                    couponUsage.UsedAt = DateTime.Now;
                }

                var history = new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = previousOrderStatus,
                    ToStatus = "Đã xác nhận",
                    ChangedByUserId = order.UserId,
                    ChangedAt = DateTime.Now,
                    Note = $"Đã thanh toán online thành công qua {method} (Mã GD: {transactionId}, Ngân hàng/Ví: {bankCode ?? "N/A"})"
                };
                _context.OrderStatusHistories.Add(history);

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                _logger.LogInformation("Đã cập nhật trạng thái PAID cho đơn hàng {OrderCode} qua {Method}", order.OrderCode, method);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "Lỗi cập nhật trạng thái thanh toán thành công cho đơn {OrderCode}", order.OrderCode);
                throw;
            }
        }

        private async Task ProcessPaymentFailureAsync(Order order, string method, string? transactionId, string? reason)
        {
            if (order.PaymentStatus == "Đã thanh toán")
            {
                return;
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var payment = order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();
                if (payment != null && payment.Status != "PAID")
                {
                    payment.Status = "FAILED";
                    payment.GatewayTransactionId = transactionId;
                    payment.UpdatedAt = DateTime.Now;
                }

                order.PaymentStatus = "Thanh toán thất bại";
                order.UpdatedAt = DateTime.Now;

                var history = new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = order.OrderStatus,
                    ToStatus = order.OrderStatus,
                    ChangedByUserId = order.UserId,
                    ChangedAt = DateTime.Now,
                    Note = $"Giao dịch qua {method} không thành công: {reason}"
                };
                _context.OrderStatusHistories.Add(history);

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "Lỗi cập nhật trạng thái thanh toán thất bại cho đơn {OrderCode}", order.OrderCode);
            }
        }
    }
}
