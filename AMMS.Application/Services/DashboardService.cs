using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.DTOs.Dashboard;

namespace AMMS.Application.Services
{
    /// <summary>
    /// Lớp mỏng bọc repository để controller không phụ thuộc trực tiếp vào
    /// Infrastructure — giữ nguyên kiến trúc Controller → Service → Repository.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        private readonly IDashboardRepository _repo;

        public DashboardService(IDashboardRepository repo) => _repo = repo;

        public Task<DashboardOverviewDto> GetOverviewAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default)
            => _repo.GetOverviewAsync(fromDate, toDate, ct);
    }
}