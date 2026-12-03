using AMMS.Shared.DTOs.Dashboard;

namespace AMMS.Infrastructure.Interfaces
{
    /// <summary>
    /// Truy vấn tổng hợp cho dashboard quản trị.
    /// Tách riêng khỏi các repository nghiệp vụ để không làm phình interface cũ.
    /// </summary>
    public interface IDashboardRepository
    {
        /// <summary>
        /// Lấy toàn bộ số liệu dashboard trong một khoảng thời gian.
        /// Mặc định 30 ngày gần nhất nếu không truyền.
        /// </summary>
        Task<DashboardOverviewDto> GetOverviewAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default);
    }
}