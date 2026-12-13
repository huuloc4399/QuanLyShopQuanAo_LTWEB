using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;
using QuanLyQuanAoWeb.Services.Payment;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Controllers
{
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IVNPayService _vnPayService;
        private readonly IMoMoService _moMoService;
        private readonly ILogger<CartController> _logger;

        public CartController(
            ApplicationDbContext context,
            IVNPayService vnPayService,
            IMoMoService moMoService,
            ILogger<CartController> logger)
        {
            _context = context;
            _vnPayService = vnPayService;
            _moMoService = moMoService;
            _logger = logger;
        }

        // Lấy hoặc tạo mới Giỏ hàng cho User hoặc Khách vãng lai qua Session
        private async Task<Cart> GetOrCreateCartAsync()
        {
            Cart? cart = null;

            if (User.Identity?.IsAuthenticated == true)
            {
                var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(userIdStr, out int userId))
                {
                    cart = await _context.Carts
                        .Include(c => c.CartItems)
                        .FirstOrDefaultAsync(c => c.UserId == userId);

                    if (cart == null)
                    {
                        cart = new Cart
                        {
                            UserId = userId,
                            CreatedAt = DateTime.Now,
                            UpdatedAt = DateTime.Now
                        };
                        _context.Carts.Add(cart);
                        await _context.SaveChangesAsync();
                    }
                    return cart;
                }
            }

            // Khách vãng lai qua Session
            var sessionId = HttpContext.Session.GetString("CartSessionId");
            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = Guid.NewGuid().ToString();
                HttpContext.Session.SetString("CartSessionId", sessionId);
            }

            cart = await _context.Carts
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync(c => c.SessionId == sessionId);

            if (cart == null)
            {
                cart = new Cart
                {
                    SessionId = sessionId,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.Carts.Add(cart);
                await _context.SaveChangesAsync();
            }

            return cart;
        }

        // GET: /Cart
        public async Task<IActionResult> Index()
        {
            try
            {
                var cart = await GetOrCreateCartAsync();

                var items = await _context.CartItems
                    .Where(ci => ci.CartId == cart.CartId)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Product)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Size)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Color)
                    .ToListAsync();

                var coupons = await _context.Coupons
                    .Where(c => c.IsActive && c.EndDate >= DateTime.Now)
                    .ToListAsync();

                ViewBag.Coupons = coupons;
                ViewBag.CartId = cart.CartId;

                return View(items);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Không thể tải giỏ hàng từ CSDL: {Msg}", ex.Message);
                ViewBag.Coupons = new List<Coupon>();
                ViewBag.CartId = 0;
                ViewBag.DbNotice = $"Thông báo CSDL: Chưa mở được cơ sở dữ liệu 'WebQuanLyQuanAoDb' ({ex.Message}). Vui lòng nạp CSDL từ file QuanLyQuanAoDb.sql.";
                return View(new List<CartItem>());
            }
        }

        // POST: /Cart/AddToCart
        [HttpPost]
        public async Task<IActionResult> AddToCart(int variantId, int quantity = 1)
        {
            if (quantity <= 0) quantity = 1;

            var variant = await _context.ProductVariants
                .Include(v => v.Product)
                .FirstOrDefaultAsync(v => v.VariantId == variantId);

            if (variant == null || !variant.IsActive || variant.Product == null || !variant.Product.IsActive)
            {
                TempData["ErrorMessage"] = "Biến thể sản phẩm không tồn tại hoặc đã ngừng kinh doanh!";
                return RedirectToAction("Index", "Home");
            }

            var activeReserved = await _context.InventoryReservations
                .Where(ir => ir.VariantId == variantId && ir.Status == "ACTIVE")
                .SumAsync(ir => (int?)ir.Quantity) ?? 0;
            int available = Math.Max(0, variant.StockQuantity - activeReserved);

            var cart = await GetOrCreateCartAsync();

            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(ci => ci.CartId == cart.CartId && ci.VariantId == variantId);

            int targetQty = (cartItem?.Quantity ?? 0) + quantity;
            if (available < targetQty)
            {
                TempData["ErrorMessage"] = $"Số lượng khả dụng trong kho chỉ còn {available} sản phẩm!";
                return RedirectToAction("Details", "Home", new { id = variant.ProductId });
            }

            if (cartItem == null)
            {
                cartItem = new CartItem
                {
                    CartId = cart.CartId,
                    VariantId = variantId,
                    Quantity = quantity,
                    AddedAt = DateTime.Now
                };
                _context.CartItems.Add(cartItem);
            }
            else
            {
                cartItem.Quantity = targetQty;
            }

            cart.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã thêm {variant.Product?.ProductName} vào giỏ hàng!";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/UpdateQuantity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
        {
            var cart = await GetOrCreateCartAsync();
            var cartItem = await _context.CartItems
                .Include(ci => ci.Variant)
                .FirstOrDefaultAsync(ci => ci.CartItemId == cartItemId && ci.CartId == cart.CartId);

            if (cartItem != null)
            {
                if (quantity <= 0)
                {
                    _context.CartItems.Remove(cartItem);
                }
                else
                {
                    if (cartItem.Variant != null)
                    {
                        var activeReserved = await _context.InventoryReservations
                            .Where(ir => ir.VariantId == cartItem.VariantId && ir.Status == "ACTIVE")
                            .SumAsync(ir => (int?)ir.Quantity) ?? 0;
                        int available = Math.Max(0, cartItem.Variant.StockQuantity - activeReserved);
                        if (available < quantity)
                        {
                            TempData["ErrorMessage"] = $"Kho chỉ còn {available} sản phẩm khả dụng!";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                    cartItem.Quantity = quantity;
                }
                cart.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/RemoveItem
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(int cartItemId)
        {
            var cart = await GetOrCreateCartAsync();
            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(ci => ci.CartItemId == cartItemId && ci.CartId == cart.CartId);
            if (cartItem != null)
            {
                _context.CartItems.Remove(cartItem);
                cart.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa sản phẩm khỏi giỏ hàng!";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: /Cart/Checkout (Yêu cầu đăng nhập mới được thanh toán)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Checkout(string? couponCode = null)
        {
            try
            {
                var cart = await GetOrCreateCartAsync();
                var items = await _context.CartItems
                    .Where(ci => ci.CartId == cart.CartId)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Product)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Size)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Color)
                    .ToListAsync();

                if (!items.Any())
                {
                    TempData["ErrorMessage"] = "Giỏ hàng của bạn đang trống! Vui lòng thêm sản phẩm trước khi thanh toán.";
                    return RedirectToAction(nameof(Index));
                }

                decimal subtotal = items.Sum(i => i.Quantity * (i.Variant?.Product?.FinalPrice ?? 0));
                decimal discountAmount = 0;
                decimal shippingFee = 0; // Miễn phí giao hàng toàn quốc

                var availableCoupons = await _context.Coupons
                    .Where(c => c.IsActive && c.EndDate >= DateTime.Now)
                    .ToListAsync();

                if (!string.IsNullOrWhiteSpace(couponCode))
                {
                    var trimmedCode = couponCode.Trim();
                    var cp = availableCoupons.FirstOrDefault(c => c.CouponCode.Equals(trimmedCode, StringComparison.OrdinalIgnoreCase));
                    if (cp == null)
                    {
                        ViewBag.CouponError = $"Mã giảm giá \"{trimmedCode}\" không tồn tại hoặc đã hết hạn.";
                    }
                    else if (cp.StartDate > DateTime.Now || cp.UsedCount >= cp.UsageLimit)
                    {
                        ViewBag.CouponError = $"Mã giảm giá \"{cp.CouponCode}\" chưa đến thời gian áp dụng hoặc đã hết lượt sử dụng.";
                    }
                    else if (subtotal < cp.MinOrderAmount)
                    {
                        ViewBag.CouponError = $"Mã \"{cp.CouponCode}\" áp dụng cho đơn từ {cp.MinOrderAmount:N0} đ trở lên.";
                    }
                    else
                    {
                        if (cp.DiscountPercent.HasValue && cp.DiscountPercent > 0)
                        {
                            discountAmount = subtotal * (cp.DiscountPercent.Value / 100m);
                            if (cp.MaxDiscountAmount.HasValue && discountAmount > cp.MaxDiscountAmount.Value)
                            {
                                discountAmount = cp.MaxDiscountAmount.Value;
                            }
                        }
                        else if (cp.DiscountAmount.HasValue && cp.DiscountAmount > 0)
                        {
                            discountAmount = Math.Min(cp.DiscountAmount.Value, subtotal);
                        }
                        ViewBag.CouponSuccess = $"Đã áp dụng mã \"{cp.CouponCode}\" (-{discountAmount:N0} đ).";
                    }
                }

                var vm = new QuanLyQuanAoWeb.Models.ViewModels.CheckoutViewModel
                {
                    Items = items,
                    Subtotal = subtotal,
                    ShippingFee = shippingFee,
                    DiscountAmount = discountAmount,
                    TotalAmount = Math.Max(0, subtotal + shippingFee - discountAmount),
                    CouponCode = couponCode,
                    AvailableCoupons = availableCoupons,
                    PaymentMethod = "COD"
                };

                // Điền sẵn thông tin khách nếu đã đăng nhập
                if (User.Identity?.IsAuthenticated == true)
                {
                    var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (int.TryParse(userIdStr, out int uid))
                    {
                        var user = await _context.Users.FindAsync(uid);
                        if (user != null)
                        {
                            vm.ReceiverName = user.FullName;
                            vm.ReceiverPhone = user.PhoneNumber ?? string.Empty;
                            vm.CustomerEmail = user.Email;
                            vm.ShippingAddress = user.Address ?? string.Empty;
                        }
                    }
                }

                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Không thể tải CSDL cho trang Checkout: {Msg}", ex.Message);
                var sampleItems = GetSampleCheckoutItems();
                var vm = new QuanLyQuanAoWeb.Models.ViewModels.CheckoutViewModel
                {
                    Items = sampleItems,
                    Subtotal = sampleItems.Sum(i => i.Quantity * (i.Variant?.Product?.FinalPrice ?? 0)),
                    ShippingFee = 0,
                    DiscountAmount = 0,
                    TotalAmount = sampleItems.Sum(i => i.Quantity * (i.Variant?.Product?.FinalPrice ?? 0)),
                    PaymentMethod = "COD",
                    ReceiverName = "Khách Hàng Thử Nghiệm",
                    ReceiverPhone = "0901234567",
                    ShippingAddress = "TP. Hồ Chí Minh"
                };
                ViewBag.DbNotice = $"Thông báo CSDL: Chưa mở được cơ sở dữ liệu 'WebQuanLyQuanAoDb' ({ex.Message}). Vui lòng nạp CSDL từ file QuanLyQuanAoDb.sql.";
                ViewBag.Notice = "Đang hiển thị dữ liệu mẫu để bạn kiểm tra giao diện thanh toán COD, VNPay, MoMo.";
                return View(vm);
            }
        }

        // POST: /Cart/Checkout (Yêu cầu đăng nhập mới được đặt hàng & thanh toán)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(QuanLyQuanAoWeb.Models.ViewModels.CheckoutViewModel model)
        {
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? tx = null;
            try
            {
                var cart = await GetOrCreateCartAsync();
                var items = await _context.CartItems
                    .Where(ci => ci.CartId == cart.CartId)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Product)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Size)
                    .Include(ci => ci.Variant)
                        .ThenInclude(v => v!.Color)
                    .ToListAsync();

                if (!items.Any())
                {
                    TempData["ErrorMessage"] = "Giỏ hàng của bạn đang trống!";
                    return RedirectToAction(nameof(Index));
                }

                model.PaymentMethod = (model.PaymentMethod ?? "COD").Trim().ToUpperInvariant();
                if (model.PaymentMethod != "COD" && model.PaymentMethod != "VNPAY" && model.PaymentMethod != "MOMO")
                {
                    model.PaymentMethod = "COD";
                }

                if (!ModelState.IsValid)
                {
                    decimal invalidSubtotal = items.Sum(i => i.Quantity * (i.Variant?.Product?.FinalPrice ?? 0));
                    decimal invalidDiscount = 0;
                    var couponsNow = await _context.Coupons.Where(c => c.IsActive && c.EndDate >= DateTime.Now).ToListAsync();
                    if (!string.IsNullOrWhiteSpace(model.CouponCode))
                    {
                        var cp = couponsNow.FirstOrDefault(c => c.CouponCode.Equals(model.CouponCode.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (cp != null && cp.StartDate <= DateTime.Now && cp.UsedCount < cp.UsageLimit && invalidSubtotal >= cp.MinOrderAmount)
                        {
                            if (cp.DiscountPercent.HasValue && cp.DiscountPercent > 0)
                            {
                                invalidDiscount = invalidSubtotal * (cp.DiscountPercent.Value / 100m);
                                if (cp.MaxDiscountAmount.HasValue && invalidDiscount > cp.MaxDiscountAmount.Value)
                                    invalidDiscount = cp.MaxDiscountAmount.Value;
                            }
                            else if (cp.DiscountAmount.HasValue && cp.DiscountAmount > 0)
                            {
                                invalidDiscount = Math.Min(cp.DiscountAmount.Value, invalidSubtotal);
                            }
                        }
                    }
                    model.Items = items;
                    model.Subtotal = invalidSubtotal;
                    model.ShippingFee = 0;
                    model.DiscountAmount = invalidDiscount;
                    model.TotalAmount = Math.Max(0, invalidSubtotal - invalidDiscount);
                    model.AvailableCoupons = couponsNow;
                    return View(model);
                }

                // Giao dịch nguyên tử Checkout theo mục 6.1 bosung.md
                tx = await _context.Database.BeginTransactionAsync();

                // 1. Kiểm tra tồn khả dụng AvailableQuantity = StockQuantity - ActiveReservedQuantity
                foreach (var item in items)
                {
                    if (item.Variant == null || !item.Variant.IsActive || item.Variant.Product == null || !item.Variant.Product.IsActive)
                    {
                        TempData["ErrorMessage"] = $"Sản phẩm {item.Variant?.Product?.ProductName ?? "trong giỏ"} hiện đã ngừng kinh doanh!";
                        return RedirectToAction(nameof(Index));
                    }

                    var activeReserved = await _context.InventoryReservations
                        .Where(ir => ir.VariantId == item.VariantId && ir.Status == "ACTIVE")
                        .SumAsync(ir => (int?)ir.Quantity) ?? 0;

                    int available = item.Variant.StockQuantity - activeReserved;
                    if (item.Quantity > available)
                    {
                        TempData["ErrorMessage"] = $"Sản phẩm {item.Variant.Product.ProductName} ({item.Variant.Size?.SizeName} - {item.Variant.Color?.ColorName}) chỉ còn {Math.Max(0, available)} sản phẩm có thể đặt!";
                        return RedirectToAction(nameof(Index));
                    }
                }

                // 2. Tính tiền hàng và kiểm tra voucher
                decimal subtotal = items.Sum(i => i.Quantity * (i.Variant?.Product?.FinalPrice ?? 0));
                decimal discountAmount = 0;
                decimal shippingFee = 0;
                Coupon? appliedCoupon = null;

                if (!string.IsNullOrWhiteSpace(model.CouponCode))
                {
                    var cpCode = model.CouponCode.Trim();
                    var cp = await _context.Coupons.FirstOrDefaultAsync(c => c.CouponCode == cpCode && c.IsActive);
                    var now = DateTime.Now;
                    if (cp != null && cp.StartDate <= now && cp.EndDate >= now && subtotal >= cp.MinOrderAmount && cp.UsedCount < cp.UsageLimit)
                    {
                        appliedCoupon = cp;
                        if (cp.DiscountPercent.HasValue && cp.DiscountPercent > 0)
                        {
                            discountAmount = subtotal * (cp.DiscountPercent.Value / 100m);
                            if (cp.MaxDiscountAmount.HasValue && discountAmount > cp.MaxDiscountAmount.Value)
                            {
                                discountAmount = cp.MaxDiscountAmount.Value;
                            }
                        }
                        else if (cp.DiscountAmount.HasValue && cp.DiscountAmount > 0)
                        {
                            discountAmount = Math.Min(cp.DiscountAmount.Value, subtotal);
                        }
                    }
                }

                decimal totalAmount = Math.Max(0, subtotal + shippingFee - discountAmount);

                // 3. Khởi tạo mã đơn hàng không lộ ID tuần tự
                string orderCode = $"ORD-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

                int? userId = null;
                if (User.Identity?.IsAuthenticated == true)
                {
                    var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (int.TryParse(uidStr, out int uid)) userId = uid;
                }

                // 4. Tạo Order
                var order = new Order
                {
                    OrderCode = orderCode,
                    UserId = userId,
                    CouponId = appliedCoupon?.CouponId,
                    OrderDate = DateTime.Now,
                    ReceiverName = model.ReceiverName.Trim(),
                    ReceiverPhone = model.ReceiverPhone.Trim(),
                    ShippingAddress = model.ShippingAddress.Trim(),
                    OrderNotes = model.OrderNotes?.Trim(),
                    CustomerEmail = model.CustomerEmail?.Trim(),
                    Subtotal = subtotal,
                    DiscountAmount = discountAmount,
                    ShippingFee = shippingFee,
                    TaxAmount = 0,
                    TotalAmount = totalAmount,
                    CurrencyCode = "VND",
                    PaymentMethod = model.PaymentMethod,
                    PaymentStatus = model.PaymentMethod == "COD" ? "Chưa thanh toán" : "Chờ thanh toán",
                    OrderStatus = "Chờ xác nhận"
                };
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // 5. Tạo OrderDetails với 5 Snapshot lịch sử và tạo InventoryReservations
                foreach (var item in items)
                {
                    var unitPrice = item.Variant?.Product?.FinalPrice ?? 0;
                    var od = new OrderDetail
                    {
                        OrderId = order.OrderId,
                        VariantId = item.VariantId,
                        Quantity = item.Quantity,
                        UnitPrice = unitPrice,
                        // Snapshot lịch sử hóa đơn vĩnh viễn theo bosung.md
                        ProductCodeSnapshot = item.Variant?.Product?.ProductCode ?? string.Empty,
                        ProductNameSnapshot = item.Variant?.Product?.ProductName ?? "Sản phẩm",
                        SKUSnapshot = item.Variant?.SKU ?? string.Empty,
                        SizeNameSnapshot = item.Variant?.Size?.SizeName ?? string.Empty,
                        ColorNameSnapshot = item.Variant?.Color?.ColorName ?? string.Empty
                    };
                    _context.OrderDetails.Add(od);

                    // Giữ tồn nguyên tử
                    var reservation = new InventoryReservation
                    {
                        OrderId = order.OrderId,
                        VariantId = item.VariantId,
                        Quantity = item.Quantity,
                        Status = "ACTIVE",
                        ExpiresAt = DateTime.Now.AddHours(24),
                        CreatedAt = DateTime.Now
                    };
                    _context.InventoryReservations.Add(reservation);
                }

                // 6. Ghi nhận giữ voucher trong CouponUsages
                if (appliedCoupon != null)
                {
                    var usage = new CouponUsage
                    {
                        CouponId = appliedCoupon.CouponId,
                        OrderId = order.OrderId,
                        UserId = userId,
                        SessionId = cart.SessionId,
                        DiscountAmount = discountAmount,
                        Status = "RESERVED",
                        ReservedAt = DateTime.Now
                    };
                    _context.CouponUsages.Add(usage);
                    appliedCoupon.UsedCount += 1;
                }

                // 7. Khởi tạo Payment
                var payment = new Payment
                {
                    OrderId = order.OrderId,
                    PaymentMethod = model.PaymentMethod,
                    Amount = totalAmount,
                    Status = "PENDING",
                    IdempotencyKey = $"PAY-{order.OrderCode}-{Guid.NewGuid():N}",
                    RefundedAmount = 0,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.Payments.Add(payment);

                // 8. Ghi nhật ký trạng thái đơn hàng OrderStatusHistory
                var history = new OrderStatusHistory
                {
                    OrderId = order.OrderId,
                    FromStatus = null,
                    ToStatus = "Chờ xác nhận",
                    ChangedByUserId = userId,
                    ChangedAt = DateTime.Now,
                    Note = $"Đơn hàng được khởi tạo thành công qua website (PTTT: {model.PaymentMethod})"
                };
                _context.OrderStatusHistories.Add(history);

                // 9. Dọn sạch giỏ hàng và commit transaction
                _context.CartItems.RemoveRange(items);
                cart.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();

                await tx.CommitAsync();

                // 10. Điều hướng theo phương thức thanh toán
                if (model.PaymentMethod == "VNPAY")
                {
                    var paymentUrl = _vnPayService.CreatePaymentUrl(order, payment, HttpContext);
                    return Redirect(paymentUrl);
                }
                else if (model.PaymentMethod == "MOMO")
                {
                    var momoRes = await _moMoService.CreatePaymentAsync(order, payment, HttpContext);
                    if (momoRes.Success && !string.IsNullOrEmpty(momoRes.PayUrl))
                    {
                        return Redirect(momoRes.PayUrl);
                    }

                    _logger.LogWarning("Không thể mở cổng MoMo tự động cho đơn {OrderCode}: {Msg}", order.OrderCode, momoRes.Message);
                    return RedirectToAction("PaymentFailed", "Payment", new { orderId = order.OrderId, message = momoRes.Message });
                }

                // COD hoặc phương thức mặc định
                TempData["SuccessMessage"] = "Đặt hàng thành công!";
                return RedirectToAction(nameof(OrderSuccess), new { id = order.OrderId });
            }
            catch (Exception ex)
            {
                if (tx != null)
                {
                    await tx.RollbackAsync();
                }
                _logger.LogError(ex, "Lỗi xử lý đặt hàng: {Message}", ex.Message);
                TempData["ErrorMessage"] = $"Lỗi xử lý đặt hàng: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
            finally
            {
                tx?.Dispose();
            }
        }

        // GET: /Cart/OrderSuccess/5
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> OrderSuccess(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .Include(o => o.Payments)
                    .Include(o => o.StatusHistories)
                    .FirstOrDefaultAsync(o => o.OrderId == id);

                if (order == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy thông tin đơn hàng!";
                    return RedirectToAction("Index", "Home");
                }

                if (!User.IsInRole("Admin") && !User.IsInRole("Staff"))
                {
                    var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!int.TryParse(uidStr, out int currentUserId) || order.UserId != currentUserId)
                    {
                        return Forbid();
                    }
                }

                return View(order);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Không thể tải thông tin đơn hàng từ CSDL: {Msg}", ex.Message);
                TempData["ErrorMessage"] = "Không thể kết nối CSDL để xem đơn hàng. Vui lòng kiểm tra CSDL.";
                return RedirectToAction("Index", "Home");
            }
        }

        private static List<CartItem> GetSampleCheckoutItems()
        {
            return new List<CartItem>
            {
                new CartItem
                {
                    CartItemId = 1,
                    Quantity = 1,
                    Variant = new ProductVariant
                    {
                        VariantId = 1,
                        StockQuantity = 50,
                        IsActive = true,
                        Size = new Size { SizeId = 1, SizeName = "L" },
                        Color = new Color { ColorId = 1, ColorName = "Đen" },
                        Product = new Product
                        {
                            ProductId = 1,
                            ProductName = "Áo Thun Cổ Tròn Doanh Nghiệp (Mẫu demo)",
                            Price = 185000,
                            DiscountPercent = 0,
                            IsActive = true,
                            MainImage = "https://images.unsplash.com/photo-1521572267360-ee0c2909d518?w=120"
                        }
                    }
                }
            };
        }
    }
}
