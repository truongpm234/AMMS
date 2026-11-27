using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn cost_estimate dạng nhẹ (ProductionService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public async Task<string?> GetEstimateProcessCsvAsync(
            int orderRequestId,
            int? acceptedEstimateId,
            CancellationToken ct = default)
        {
            var query = _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId);

            if (acceptedEstimateId.HasValue && acceptedEstimateId.Value > 0)
            {
                var accepted = await query
                    .Where(x => x.estimate_id == acceptedEstimateId.Value)
                    .Select(x => x.production_processes)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrWhiteSpace(accepted))
                    return accepted;
            }

            return await query
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .Select(x => x.production_processes)
                .FirstOrDefaultAsync(ct);
        }
    }
}
