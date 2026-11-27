using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Các truy vấn "nhẹ" (projection) phục vụ ProductionService / TaskScanService / GroupProductionService.
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<ProductionFullRow>> GetProductionsByOrderIdNoTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .Select(x => new ProductionFullRow
                {
                    prod_id = x.prod_id,
                    code = x.code,
                    order_id = x.order_id,
                    manager_id = x.manager_id,
                    status = x.status,
                    prod_kind = x.prod_kind,
                    prod_method = x.prod_method,
                    product_type_id = x.product_type_id,
                    sub_product_id = x.sub_product_id,
                    sub_product_used_qty = x.sub_product_used_qty,
                    nvl_qty = x.nvl_qty,
                    is_full_process = x.is_full_process,
                    is_priority = x.is_priority,
                    created_at = x.created_at,
                    planned_start_date = x.planned_start_date,
                    planned_end_date = x.planned_end_date,
                    actual_start_date = x.actual_start_date,
                    end_date = x.end_date,
                    group_process_codes = x.group_process_codes,
                    group_total_qty = x.group_total_qty,
                    production_approval_flow = x.production_approval_flow,
                    import_recieve_path = x.import_recieve_path,
                    gm_note = x.gm_note,
                    mgr_note = x.mgr_note,
                    gm_proposed_method = x.gm_proposed_method,
                    note = x.note
                })
                .ToListAsync(ct);
        }

        public Task<List<TaskLogRow>> GetTaskLogRowsByProdIdAsync(int prodId, string? action, CancellationToken ct = default)
        {
            var query =
                from l in _db.task_logs.AsNoTracking()
                join t in _db.tasks.AsNoTracking() on l.task_id equals t.task_id
                where t.prod_id == prodId
                select l;

            if (!string.IsNullOrWhiteSpace(action))
                query = query.Where(l => l.action_type == action);

            return query
                .Select(l => new TaskLogRow
                {
                    log_id = l.log_id,
                    task_id = l.task_id,
                    action_type = l.action_type,
                    qty_good = l.qty_good ?? 0,
                    log_time = l.log_time,
                    reason = l.reason,
                    material_usage_json = l.material_usage_json,
                    report_image_url = l.report_image_url,
                    scanned_by_user_id = l.scanned_by_user_id,
                    scanned_code = l.scanned_code
                })
                .ToListAsync(ct);
        }

        public Task<List<StockMoveRow>> GetStockMoveRowsByReferenceAsync(IEnumerable<string>? references, CancellationToken ct = default)
        {
            var refs = (references ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            return _db.stock_moves
                .AsNoTracking()
                .Where(x => x.ref_doc != null && refs.Contains(x.ref_doc))
                .Select(x => new StockMoveRow
                {
                    move_id = x.move_id,
                    material_id = x.material_id,
                    type = x.type,
                    qty = x.qty,
                    ref_doc = x.ref_doc,
                    move_date = x.move_date
                })
                .ToListAsync(ct);
        }

        public Task<decimal> GetOrderItemQtyAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .Select(x => (decimal)x.quantity)
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetOrderItemProcessCsvAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .Select(x => x.production_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<int?> GetOrderItemProductTypeIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .Select(x => x.product_type_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetProductTypeCodeByIdAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_types
                .AsNoTracking()
                .Where(x => x.product_type_id == productTypeId)
                .Select(x => x.code)
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetProductTypeNameByIdAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_types
                .AsNoTracking()
                .Where(x => x.product_type_id == productTypeId)
                .Select(x => x.name)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<Dictionary<int, string?>> GetProductTypeNamesByIdsAsync(IEnumerable<int> productTypeIds, CancellationToken ct = default)
        {
            var ids = (productTypeIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return new Dictionary<int, string?>();

            return await _db.product_types
                .AsNoTracking()
                .Where(x => ids.Contains(x.product_type_id))
                .ToDictionaryAsync(
                    x => x.product_type_id,
                    x => (string?)x.name,
                    ct);
        }

        public async Task<cost_estimate?> GetAcceptedOrLatestEstimateAsync(
            int orderRequestId,
            int? acceptedEstimateId,
            CancellationToken ct = default)
        {
            if (acceptedEstimateId.HasValue && acceptedEstimateId.Value > 0)
            {
                var accepted = await _db.cost_estimates
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.estimate_id == acceptedEstimateId.Value &&
                        x.order_request_id == orderRequestId,
                        ct);

                if (accepted != null)
                    return accepted;
            }

            return await _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId)
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetSubProductProcessByIdAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .Where(x => x.id == subProductId)
                .Select(x => x.product_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<product_type_process>> GetProductTypeProcessEntitiesAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_type_processes
                .AsNoTracking()
                .Where(x => x.product_type_id == productTypeId && (x.is_active ?? true))
                .OrderBy(x => x.seq_num)
                .ToListAsync(ct);
        }

        public Task<List<task_qty>> GetTaskQtysByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.task_qtys
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .ToListAsync(ct);
        }

        public Task<List<int>> GetTaskIdsHavingLogsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.task_logs
                .AsNoTracking()
                .Where(x => x.task_id.HasValue && ids.Contains(x.task_id.Value))
                .Select(x => x.task_id!.Value)
                .Distinct()
                .ToListAsync(ct);
        }

        public Task<List<TaskLogRow>> GetTaskLogsByTaskIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.task_logs
                .AsNoTracking()
                .Where(x => x.task_id.HasValue && ids.Contains(x.task_id.Value))
                .OrderBy(x => x.log_time)
                .Select(x => new TaskLogRow
                {
                    log_id = x.log_id,
                    task_id = x.task_id,
                    action_type = x.action_type,
                    qty_good = x.qty_good ?? 0,
                    log_time = x.log_time,
                    reason = x.reason,
                    material_usage_json = x.material_usage_json,
                    report_image_url = x.report_image_url,
                    scanned_by_user_id = x.scanned_by_user_id,
                    scanned_code = x.scanned_code,
                    reference_input_json = x.reference_input_json,
                    output_json = x.output_json
                })
                .ToListAsync(ct);
        }

        public Task<List<production>> GetProductionsByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.productions
                .Where(x => ids.Contains(x.prod_id))
                .ToListAsync(ct);
        }

        public Task<string?> GetProductionCodeByIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.prod_id == prodId)
                .Select(x => x.code)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetTasksWithProcessTrackingByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .Include(x => x.process)
                .Where(x => x.prod_id == prodId)
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task<List<task>> GetTasksWithProcessTrackingByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<task>());

            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x => x.prod_id.HasValue && ids.Contains(x.prod_id.Value))
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task AddTaskAsync(task entity)
            => _db.tasks.AddAsync(entity).AsTask();

        public Task AddTaskLinkAsync(task_link entity)
            => _db.task_links.AddAsync(entity).AsTask();

        public Task<task?> GetPreviousTaskWithProcessAsync(int prodId, int excludeTaskId, int beforeSeq, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id == prodId &&
                    x.task_id != excludeTaskId &&
                    (x.seq_num ?? int.MaxValue) < beforeSeq)
                .OrderByDescending(x => x.seq_num)
                .ThenByDescending(x => x.task_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<TaskProcessCodeEntityRow>> GetTasksWithProcessTrackedByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return (
                from t in _db.tasks.AsNoTracking().Include(x => x.process)
                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()
                where t.prod_id.HasValue && ids.Contains(t.prod_id.Value)
                select new TaskProcessCodeEntityRow
                {
                    Task = t,
                    process_code = pp != null ? pp.process_code : null
                }
            ).ToListAsync(ct);
        }

        public Task<List<DateTime>> GetDeliveryDatesByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.orders
                .AsNoTracking()
                .Where(x => ids.Contains(x.order_id) && x.delivery_date != null)
                .Select(x => x.delivery_date!.Value)
                .ToListAsync(ct);
        }

        public Task<production?> GetProductionByProdIdAndOrderIdNoTrackingAsync(int prodId, int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.prod_id == prodId && x.order_id == orderId, ct);
        }
    }
}
