using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn phục vụ tính toán kế hoạch máy cho group production.
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<product_type_process>> GetProductTypeProcessStepsAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_type_processes
                .AsNoTracking()
                .Where(x =>
                    x.product_type_id == productTypeId &&
                    (x.is_active ?? true))
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.process_id)
                .ToListAsync(ct);
        }

        public Task<List<machine>> GetActiveMachinesNoTrackingAsync(CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active)
                .ToListAsync(ct);
        }

        public Task<List<TaskBusyInterval>> GetUnfinishedBusyIntervalsByMachineAsync(string machineCodeUpper, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()

                join p0 in _db.productions.AsNoTracking()
                    on t.prod_id equals p0.prod_id into pj
                from p in pj.DefaultIfEmpty()

                where t.machine != null
                      && t.machine.Trim().ToUpper() == machineCodeUpper
                      && !(t.status != null && t.status.ToUpper() == "FINISHED")
                      && (
                            p == null ||
                            p.status == null ||
                            (
                                p.status.ToUpper() != "CANCELLED" &&
                                p.status.ToUpper() != "COMPLETED" &&
                                p.status.ToUpper() != "FINISHED" &&
                                p.status.ToUpper() != "IMPORTING" &&
                                p.status.ToUpper() != "DELIVERY"
                            )
                         )

                select new TaskBusyInterval
                {
                    Start = t.start_time ?? t.planned_start_time,
                    End = t.end_time ?? t.planned_end_time
                }
            ).ToListAsync(ct);
        }
    }
}
