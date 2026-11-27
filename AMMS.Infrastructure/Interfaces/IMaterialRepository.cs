using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Models;
using AMMS.Shared.DTOs.Common;
using AMMS.Shared.DTOs.Materials;
using AMMS.Shared.DTOs.Orders;

namespace AMMS.Infrastructure.Interfaces
{
    public interface IMaterialRepository
    {
        Task<material?> GetByCodeAsync(string code);
        Task<List<material>> GetAll();
        Task<material> GetByIdAsync(int id);
        Task UpdateAsync(material entity);
        Task SaveChangeAsync();
        Task<List<material>> GetMaterialByTypeSongAsync();
        Task<List<material>> GetMaterialByTypeMangAsync();
        Task<PagedResultLite<MaterialShortageDto>> GetShortageForAllOrdersPagedAsync(
            int page, int pageSize, CancellationToken ct = default);
        Task<MaterialTypePaperDto> GetAllPaperTypeAsync();
        Task<MaterialTypeGlueDto> GetAllBoiGlueTypeAsync();
        Task<MaterialTypeGlueDto> GetAllDanGlueTypeAsync();
        Task<MaterialTypeGlueDto> GetAllPhuGlueTypeAsync();
        Task<bool> IncreaseStockAsync(int materialId, decimal quantity);
        Task<bool> DecreaseStockAsync(int materialId, decimal quantity);
        Task<PagedResultLite<MaterialStockAlertDto>> GetMaterialStockAlertsPagedAsync(
    int page,
    int pageSize,
    decimal nearMinThresholdPercent = 0.2m,
    CancellationToken ct = default);
        Task<OrderMaterialsResponse?> GetMaterialsByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<OrderMaterialsSource?> GetOrderMaterialsSourceAsync(int orderId, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);
        Task<string?> GetMaterialNameByCodeAsync(string code, CancellationToken ct = default);
        Task<material?> GetByCodeTrackingAsync(string code, CancellationToken ct = default);
        Task AddMaterialAsync(material entity);
        Task<List<material>> GetByIdsTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default);
    }
}
