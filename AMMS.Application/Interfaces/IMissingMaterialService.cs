using AMMS.Infrastructure.Entities;
using AMMS.Shared.DTOs.Common;
using AMMS.Shared.DTOs.Orders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace AMMS.Application.Interfaces
{
    public interface IMissingMaterialService
    {
        Task<PagedResultLite<MissingMaterialDto>> GetPagedAsync(int page, int pageSize, CancellationToken ct = default);
        Task<byte[]> ExportExcelAsync(int page, int pageSize, CancellationToken ct = default);
        Task<GenerateMissingMaterialPurchasePdfResponse> GeneratePurchasePdfAsync(List<long> missIds, CancellationToken ct = default);
        Task<object> RecalculateAsync(CancellationToken ct = default);
        Task<List<AMMS.Infrastructure.Entities.AMMS.Infrastructure.Entities.missing_material>> GetActiveMissingByMaterialIdsTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default);
    }
}
