using AMMS.Shared.DTOs.Dashboard;

namespace AMMS.Application.Interfaces
{
    /// <summary>
    /// Số liệu tổng hợp cho dashboard quản trị hệ thống.
    /// </summary>
    public interface IDashboardService
    {
        /// <summary>
        /// Snapshot toàn bộ dashboard. Không truyền khoảng ngày thì mặc định
        /// 30 ngày gần nhất (tính theo giờ VN).
        /// </summary>
        Task<DashboardOverviewDto> GetOverviewAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default);
    }
}