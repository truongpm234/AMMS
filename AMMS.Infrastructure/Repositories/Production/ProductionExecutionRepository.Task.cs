using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn LINQ/EF Core cho task, task_link, task_qty, task_log.
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<task?> GetTaskWithTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetGroupTaskWithTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<List<task>> GetTasksWithTrackingByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .Where(x => x.prod_id == prodId)
                .OrderBy(x => x.seq_num)
                .ToListAsync(ct);
        }

        public Task<List<task>> GetTasksWithTrackingByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = prodIds?.Distinct().ToList() ?? new List<int>();

            return _db.tasks
                .Where(x => x.prod_id.HasValue && ids.Contains(x.prod_id.Value))
                .OrderBy(x => x.prod_id)
                .ThenBy(x => x.seq_num)
                .ToListAsync(ct);
        }

        public Task<int> CountTasksByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .CountAsync(x => x.prod_id == prodId, ct);
        }

        public Task<List<task_link>> GetTaskLinksByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x => x.group_task_id == groupTaskId)
                .ToListAsync(ct);
        }

        public Task<List<task_qty>> GetTaskQtysByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_qtys
                .AsNoTracking()
                .Where(x => x.group_task_id == groupTaskId)
                .ToListAsync(ct);
        }

        public Task<List<task_log>> GetTaskLogsByTaskIdAsync(int taskId, CancellationToken ct = default)
        {
            return _db.task_logs
                .AsNoTracking()
                .Where(x => x.task_id == taskId)
                .ToListAsync(ct);
        }

        public Task<List<task_link>> GetActiveTaskLinksByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .ToListAsync(ct);
        }

        public Task<List<task>> GetUnfinishedTasksBeforeSeqAsync(int prodId, int seqNum, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id == prodId &&
                    x.seq_num.HasValue &&
                    x.seq_num.Value < seqNum &&
                    (x.status == null || x.status.ToUpper() != "FINISHED"))
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task<List<task_link>> GetOtherLinksBySingleProdIdAsync(int singleProdId, int excludeGroupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x =>
                    x.single_prod_id == singleProdId &&
                    x.group_task_id != excludeGroupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .ToListAsync(ct);
        }

        public Task<Dictionary<int, task>> GetTasksWithProcessByIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = taskIds?.Distinct().ToList() ?? new List<int>();

            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x => ids.Contains(x.task_id))
                .ToDictionaryAsync(x => x.task_id, ct);
        }

        public Task<bool> HasAllocatedQtyAsync(int groupTaskId, int orderId, string processCode, CancellationToken ct = default)
        {
            var normalized = (processCode ?? string.Empty).Trim().ToUpperInvariant();

            return _db.task_qtys
                .AsNoTracking()
                .AnyAsync(x =>
                    x.group_task_id == groupTaskId &&
                    x.order_id == orderId &&
                    x.process_code != null &&
                    x.process_code.Trim().ToUpper() == normalized &&
                    x.qty_good > 0,
                    ct);
        }
    }
}
