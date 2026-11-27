using Hangfire.Dashboard;
using System.Security.Claims;

namespace AMMS.API.Infrastructure
{
    /// <summary>
    /// Chỉ cho phép user có role admin (roleid = 1) truy cập Hangfire dashboard.
    ///
    /// Lưu ý: Hangfire dashboard KHÔNG đi qua [Authorize] của MVC,
    /// nên phải tự kiểm tra claims ở đây.
    /// </summary>
    public sealed class HangfireAdminAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            var http = context.GetHttpContext();
            var user = http.User;

            // Chưa đăng nhập -> chặn
            if (user?.Identity?.IsAuthenticated != true)
                return false;

            // Phải là admin (roleid = 1)
            var roleId = user.FindFirstValue("roleid");
            return roleId == "1";
        }
    }
}
