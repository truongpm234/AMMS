using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn phục vụ lập lịch sản xuất (ProductionSchedulingService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public async Task<decimal?> GetMinStartWaitHoursAsync(CancellationToken ct = default)
        {
            return await _db.estimate_config
                .AsNoTracking()
                .Where(x =>
                    x.config_group == "planning" &&
                    x.config_key == "min_start_wait_hours")
                .OrderByDescending(x => x.updated_at)
                .Select(x => (decimal?)x.value_num)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<string>> GetDefaultProcessCodesByProductTypeAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_type_processes
                .AsNoTracking()
                .Where(x =>
                    x.product_type_id == productTypeId &&
                    (x.is_active ?? true))
                .OrderBy(x => x.seq_num)
                .Select(x => x.process_code ?? "")
                .ToListAsync(ct);
        }

        public Task<List<ProductTypeProcessRow>> GetProcessCodesWithIdByProductTypeAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_type_processes
                .AsNoTracking()
                .Where(x =>
                    x.product_type_id == productTypeId &&
                    (x.is_active ?? true))
                .OrderBy(x => x.seq_num)
                .Select(x => new ProductTypeProcessRow
                {
                    process_id = x.process_id,
                    process_code = x.process_code,
                    process_name = x.process_name
                })
                .ToListAsync(ct);
        }

        public Task<List<machine>> GetActiveMachinesByCodeAsync(string machineCode, CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active && x.machine_code == machineCode)
                .OrderBy(x => x.machine_code)
                .ToListAsync(ct);
        }

        public Task<List<machine>> GetActiveMachinesByProcessCodeAsync(string processCode, CancellationToken ct = default)
        {
            var pcode = (processCode ?? string.Empty).Trim().ToUpperInvariant();

            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active && x.process_code != null)
                .Where(x => x.process_code!.Trim().ToUpper() == pcode)
                .OrderByDescending(x => x.capacity_per_hour)
                .ThenBy(x => x.machine_code)
                .ToListAsync(ct);
        }

        public Task<List<machine>> GetActiveMachinesAsync(CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active)
                .OrderBy(x => x.machine_code)
                .ToListAsync(ct);
        }

        public async Task<List<TaskBusyInterval>> GetBusyIntervalsByMachineAsync(string machineCode, CancellationToken ct = default)
        {
            return await (
                from t in _db.tasks.AsNoTracking()
                join p in _db.productions.AsNoTracking()
                    on t.prod_id equals p.prod_id into pj
                from p in pj.DefaultIfEmpty()

                where t.machine != null
                      && t.machine.Trim().ToUpper() == machineCode
                      && (
                            p == null ||
                            p.status == null ||
                            (
                                p.status.ToUpper() != "CANCELLED" &&
                                p.status.ToUpper() != "COMPLETED"
                            )
                         )

                select new TaskBusyInterval
                {
                    Start = t.start_time ?? t.planned_start_time,
                    End = t.end_time ?? t.planned_end_time
                }
            ).ToListAsync(ct);
        }

        public Task<List<production>> GetFallbackDeliveredProductionsAsync(DateTime from, DateTime to, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x =>
                    x.order_id != null &&
                    x.end_date != null)
                .ToListAsync(ct);
        }

        public Task<List<task>> GetFinishedTasksWithProductionAsync(DateTime from, DateTime to, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()
                join p in _db.productions.AsNoTracking() on t.prod_id equals p.prod_id
                where t.end_time != null
                select t
            ).ToListAsync(ct);
        }

        public Task<List<order_request>> GetRequestsWithEstimatesAsync(CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public Task<bool> TaskLogExistsAsync(int taskId, string action, CancellationToken ct = default)
        {
            return _db.task_logs
                .AsNoTracking()
                .AnyAsync(x =>
                    x.task_id == taskId &&
                    x.action_type == action,
                    ct);
        }
    }
}
