using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn phục vụ kiểm tra phụ thuộc giữa các công đoạn / production (ProductionDependencyValidator).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<string?> GetSubProductProductProcessAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .Where(x => x.id == subProductId)
                .Select(x => x.product_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetUnfinishedPreviousTasksAsync(task currentTask, CancellationToken ct = default)
        {
            var prodId = currentTask.prod_id!.Value;
            var currentSeq = currentTask.seq_num!.Value;
            var currentTaskId = currentTask.task_id;

            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id == prodId &&
                    x.task_id != currentTaskId &&
                    x.seq_num.HasValue &&
                    x.seq_num.Value < currentSeq &&
                    (x.status == null || x.status.ToUpper() != "FINISHED"))
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public async Task<List<PreviousStageTaskRef>> GetPreviousStageCandidateTasksAsync(int orderId, CancellationToken ct = default)
        {
            /*
             * 1. Task trực tiếp trong production có order_id.
             *    Ví dụ: SINGLE RALO,CAT,IN của order; SPLIT BE,DUT,DAN của order.
             */
            var directTasks = await (
                from t in _db.tasks.AsNoTracking()

                join p in _db.productions.AsNoTracking()
                    on t.prod_id equals p.prod_id

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where p.order_id == orderId
                      && (p.status == null || p.status.ToUpper() != "CANCELLED")

                select new PreviousStageTaskRef
                {
                    task_id = t.task_id,
                    prod_id = p.prod_id,
                    prod_kind = p.prod_kind,
                    process_code = pp != null ? pp.process_code : null,
                    status = t.status,
                    end_time = t.end_time,
                    created_at = p.created_at
                }
            ).ToListAsync(ct);

            /*
             * 2. Task trong GROUP thông qua task_links
             *    (GROUP không có order_id trực tiếp trong bảng productions).
             */
            var linkedGroupTasks = await (
                from tl in _db.task_links.AsNoTracking()

                join gt in _db.tasks.AsNoTracking()
                    on tl.group_task_id equals gt.task_id

                join gp in _db.productions.AsNoTracking()
                    on tl.group_prod_id equals gp.prod_id

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on gt.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where tl.order_id == orderId
                      && (tl.status == null || tl.status.ToUpper() != "CANCELLED")
                      && (gp.status == null || gp.status.ToUpper() != "CANCELLED")

                select new PreviousStageTaskRef
                {
                    task_id = gt.task_id,
                    prod_id = gp.prod_id,
                    prod_kind = gp.prod_kind,
                    process_code = pp != null ? pp.process_code : tl.process_code,
                    status = gt.status,
                    end_time = gt.end_time,
                    created_at = gp.created_at
                }
            ).ToListAsync(ct);

            /*
             * 3. Fallback theo task_qtys.
             *    Dùng khi group task đã finish và có allocation output cho từng order.
             */
            var qtyRows = await _db.task_qtys
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .Select(x => new PreviousStageTaskRef
                {
                    task_id = x.group_task_id,
                    prod_id = null,
                    prod_kind = "GROUP_QTY",
                    process_code = x.process_code,
                    status = "Finished",
                    end_time = x.created_at,
                    created_at = x.created_at
                })
                .ToListAsync(ct);

            return directTasks
                .Concat(linkedGroupTasks)
                .Concat(qtyRows)
                .ToList();
        }

        public Task<ProductionSummaryRow?> GetProductionSummaryByIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.prod_id == prodId)
                .Select(x => new ProductionSummaryRow
                {
                    prod_id = x.prod_id,
                    order_id = x.order_id,
                    prod_kind = x.prod_kind,
                    code = x.code,
                    status = x.status
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<int>> GetProdOrderOrderIdsAsync(int prodId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .AsNoTracking()
                .Where(x => x.prod_id == prodId && x.status == "Active")
                .Select(x => x.order_id)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(ct);
        }

        public Task<string?> GetFirstOrderItemProcessAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .Select(x => x.production_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<TaskStatusRow>> GetProductionTaskSummaryAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Where(x => x.prod_id == prodId)
                .Select(x => new TaskStatusRow
                {
                    status = x.status,
                    end_time = x.end_time
                })
                .ToListAsync(ct);
        }

        public Task<List<ProductionSummaryRow>> GetProductionsByOrderIdExcludingAsync(int orderId, int excludeProdId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x =>
                    x.order_id == orderId &&
                    x.prod_id != excludeProdId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .Select(x => new ProductionSummaryRow
                {
                    prod_id = x.prod_id,
                    order_id = x.order_id,
                    prod_kind = x.prod_kind,
                    code = x.code,
                    status = x.status
                })
                .ToListAsync(ct);
        }
    }
}
