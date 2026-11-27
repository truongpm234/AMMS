using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn năng lực máy (ProductionService.GetMachineReadinessAsync).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<machine>> GetActiveMachinesOrderedByProcessAsync(CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active)
                .OrderBy(x => x.process_code)
                .ThenBy(x => x.machine_code)
                .ToListAsync(ct);
        }
    }
}
