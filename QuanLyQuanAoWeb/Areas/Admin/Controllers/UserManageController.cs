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
    [RequirePermission("USER_MANAGE")]
    public class UserManageController : Controller
    {
        private readonly ApplicationDbContext _context;

        public UserManageController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Admin/UserManage (hỗ trợ lọc khách hàng hoặc toàn bộ tài khoản)
        public async Task<IActionResult> Index(string? roleFilter, string? keyword)
        {
            var query = _context.Users
                .Include(u => u.Role)
                .Include(u => u.Orders)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(roleFilter))
            {
                query = query.Where(u => u.Role != null && u.Role.RoleName == roleFilter);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim().ToLower();
                query = query.Where(u =>
                    u.Username.ToLower().Contains(k) ||
                    u.FullName.ToLower().Contains(k) ||
                    (u.Email != null && u.Email.ToLower().Contains(k)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(k)));
            }

            ViewBag.RoleFilter = roleFilter;
            ViewBag.Keyword = keyword;
            ViewBag.Roles = await _context.Roles.OrderBy(r => r.RoleId).ToListAsync();

            var users = await query.OrderBy(u => u.RoleId).ThenByDescending(u => u.UserId).ToListAsync();
            return View(users);
        }

        // GET: /Admin/UserManage/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var user = await _context.Users
                .Include(u => u.Role)
                .Include(u => u.Orders)
                .Include(u => u.Addresses)
                .FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null) return NotFound();

            ViewBag.Roles = await _context.Roles.OrderBy(r => r.RoleId).ToListAsync();
            return View(user);
        }

        // POST: /Admin/UserManage/ToggleActive
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleActive(int userId)
        {
            var currentUserIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(currentUserIdStr, out int currentUserId) && currentUserId == userId)
            {
                TempData["Error"] = "Không thể tự khóa tài khoản đang đăng nhập!";
                return RedirectToAction(nameof(Index));
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            user.IsActive = !user.IsActive;
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["Success"] = user.IsActive
                ? $"Đã mở khóa tài khoản \"{user.Username}\"."
                : $"Đã khóa tài khoản \"{user.Username}\".";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Admin/UserManage/ChangeRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ChangeRole(int userId, int roleId)
        {
            var currentUserIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? currentUserId = int.TryParse(currentUserIdStr, out int uid) ? uid : null;

            if (currentUserId == userId)
            {
                TempData["Error"] = "Không thể tự thay đổi vai trò của chính mình!";
                return RedirectToAction(nameof(Details), new { id = userId });
            }

            var user = await _context.Users.FindAsync(userId);
            var role = await _context.Roles.FindAsync(roleId);
            if (user == null || role == null) return NotFound();

            using var tx = await _context.Database.BeginTransactionAsync();
            user.RoleId = roleId;
            user.UpdatedAt = DateTime.Now;

            var oldUserRoles = await _context.UserRoles.Where(ur => ur.UserId == userId).ToListAsync();
            _context.UserRoles.RemoveRange(oldUserRoles);
            _context.UserRoles.Add(new UserRole
            {
                UserId = userId,
                RoleId = roleId,
                AssignedAt = DateTime.Now,
                AssignedByUserId = currentUserId
            });

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = $"Đã gán vai trò \"{role.RoleName}\" cho tài khoản \"{user.Username}\"!";
            return RedirectToAction(nameof(Details), new { id = userId });
        }
    }
}
