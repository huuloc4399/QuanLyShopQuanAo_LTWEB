using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using QuanLyQuanAoWeb.Models;

namespace QuanLyQuanAoWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class RbacController : Controller
    {
        private readonly ApplicationDbContext _context;

        public RbacController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Admin/Rbac
        public async Task<IActionResult> Index()
        {
            var roles = await _context.Roles
                .Include(r => r.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
                .Include(r => r.Users)
                .OrderBy(r => r.RoleId)
                .ToListAsync();

            var permissions = await _context.Permissions
                .OrderBy(p => p.Module)
                .ThenBy(p => p.PermissionId)
                .ToListAsync();

            ViewBag.Permissions = permissions;
            return View(roles);
        }

        // POST: /Admin/Rbac/UpdateRolePermissions
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRolePermissions(int roleId, int[] selectedPermissionIds)
        {
            var role = await _context.Roles.FindAsync(roleId);
            if (role == null) return NotFound();

            selectedPermissionIds ??= Array.Empty<int>();
            var selectedSet = selectedPermissionIds.ToHashSet();

            // Bảo vệ vai trò Admin luôn giữ quyền USER_MANAGE để tránh tự khóa quyền quản trị
            if (role.RoleName == "Admin")
            {
                var userManagePerm = await _context.Permissions.FirstOrDefaultAsync(p => p.PermissionCode == "USER_MANAGE");
                if (userManagePerm != null)
                {
                    selectedSet.Add(userManagePerm.PermissionId);
                }
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            var existing = await _context.RolePermissions.Where(rp => rp.RoleId == roleId).ToListAsync();
            _context.RolePermissions.RemoveRange(existing);

            foreach (var permId in selectedSet)
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = permId
                });
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = $"Đã cập nhật ma trận quyền hạn cho vai trò \"{role.RoleName}\" ({selectedSet.Count} quyền).";
            return RedirectToAction(nameof(Index));
        }
    }
}
