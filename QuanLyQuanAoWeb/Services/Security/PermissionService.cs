using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using QuanLyQuanAoWeb.Data;
using System.Security.Claims;

namespace QuanLyQuanAoWeb.Services.Security
{
    public interface IPermissionService
    {
        Task<HashSet<string>> GetUserPermissionsAsync(ClaimsPrincipal user);
        Task<bool> HasPermissionAsync(ClaimsPrincipal user, params string[] permissionCodes);
    }

    public class PermissionService : IPermissionService
    {
        private readonly ApplicationDbContext _context;
        private HashSet<string>? _cachedPermissions;
        private int? _cachedUserId;

        public PermissionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<HashSet<string>> GetUserPermissionsAsync(ClaimsPrincipal user)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (user.Identity?.IsAuthenticated != true)
            {
                return result;
            }

            // Vai trò Admin luôn có toàn quyền để tránh bị tự khóa khỏi hệ thống
            if (user.IsInRole("Admin"))
            {
                var allCodes = await _context.Permissions
                    .Where(p => p.IsActive)
                    .Select(p => p.PermissionCode)
                    .ToListAsync();
                foreach (var code in allCodes)
                {
                    result.Add(code);
                }
                return result;
            }

            var uidStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(uidStr, out int userId))
            {
                return result;
            }

            if (_cachedPermissions != null && _cachedUserId == userId)
            {
                return _cachedPermissions;
            }

            // Đọc vai trò hiện tại trực tiếp từ DB (User.RoleId và bảng UserRoles)
            var dbUser = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == userId && u.IsActive)
                .Select(u => new
                {
                    u.RoleId,
                    ExtraRoleIds = u.UserRoles.Select(ur => ur.RoleId).ToList()
                })
                .FirstOrDefaultAsync();

            if (dbUser == null)
            {
                return result;
            }

            var roleIds = dbUser.ExtraRoleIds;
            if (!roleIds.Contains(dbUser.RoleId))
            {
                roleIds.Add(dbUser.RoleId);
            }

            var codes = await _context.RolePermissions
                .AsNoTracking()
                .Where(rp => roleIds.Contains(rp.RoleId) && rp.Permission != null && rp.Permission.IsActive)
                .Select(rp => rp.Permission!.PermissionCode)
                .Distinct()
                .ToListAsync();

            foreach (var code in codes)
            {
                result.Add(code);
            }

            _cachedUserId = userId;
            _cachedPermissions = result;
            return result;
        }

        public async Task<bool> HasPermissionAsync(ClaimsPrincipal user, params string[] permissionCodes)
        {
            if (user.Identity?.IsAuthenticated != true)
            {
                return false;
            }

            if (user.IsInRole("Admin"))
            {
                return true;
            }

            if (permissionCodes == null || permissionCodes.Length == 0)
            {
                return false;
            }

            var userPerms = await GetUserPermissionsAsync(user);
            return permissionCodes.Any(code => userPerms.Contains(code));
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class RequirePermissionAttribute : TypeFilterAttribute
    {
        public RequirePermissionAttribute(params string[] permissionCodes)
            : base(typeof(RequirePermissionFilter))
        {
            Arguments = new object[] { permissionCodes };
        }
    }

    public class RequirePermissionFilter : IAsyncAuthorizationFilter
    {
        private readonly IPermissionService _permissionService;
        private readonly string[] _permissionCodes;

        public RequirePermissionFilter(IPermissionService permissionService, string[] permissionCodes)
        {
            _permissionService = permissionService;
            _permissionCodes = permissionCodes;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }

            bool allowed = await _permissionService.HasPermissionAsync(user, _permissionCodes);
            if (!allowed)
            {
                context.Result = new RedirectToActionResult("AccessDenied", "Account", new { area = "" });
            }
        }
    }
}
