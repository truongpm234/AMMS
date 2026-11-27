using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn phục vụ luồng quét QR tại xưởng (TaskScanService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<task?> GetTaskWithProdAndProcessNoTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.prod)
                .Include(x => x.process)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetNextTaskBySequenceNoTrackingAsync(int currentTaskId, int? prodId, CancellationToken ct = default)
        {
            if (!prodId.HasValue)
                return Task.FromResult<task?>(null);

            var nextTaskId = currentTaskId + 1;

            return _db.tasks
                .SingleOrDefaultAsync(nt => nt.task_id == nextTaskId && nt.prod_id == prodId.Value);
        }

        public Task<decimal> SumActiveTaskLinkPlanQtyAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .SumAsync(x => (decimal)x.qty_plan, ct);
        }

        public Task<List<task_link>> GetActiveTaskLinksOrderedAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .OrderBy(x => x.id)
                .ToListAsync(ct);
        }

        public Task<List<task_link>> GetActiveTaskLinksTrackingAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .ToListAsync(ct);
        }

        public Task<List<task_link>> GetActiveTaskLinksNoTrackingAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .AsNoTracking()
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .ToListAsync(ct);
        }

        public Task<List<material>> GetMaterialsByCodesAsync(IEnumerable<string?> codes, CancellationToken ct = default)
        {
            var list = (codes ?? Enumerable.Empty<string?>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim())
                .Distinct()
                .ToList();

            if (list.Count == 0)
                return Task.FromResult(new List<material>());

            return _db.materials
                .AsNoTracking()
                .Where(x => list.Contains(x.code))
                .ToListAsync(ct);
        }

        public Task<material?> GetMaterialByCodeTrackingAsync(string code, CancellationToken ct = default)
        {
            var normalized = (code ?? string.Empty).Trim();

            return _db.materials
                .FirstOrDefaultAsync(x => x.code == normalized, ct);
        }

        public Task<material?> GetMaterialByCodeNoTrackingAsync(string code, CancellationToken ct = default)
        {
            var normalized = (code ?? string.Empty).Trim();

            return _db.materials
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.code == normalized, ct);
        }

        public Task AddSubProductAsync(sub_product entity)
            => _db.sub_products.AddAsync(entity).AsTask();

        public Task AddStockMoveAsync(stock_move entity)
            => _db.stock_moves.AddAsync(entity).AsTask();

        public void RemoveTaskQtys(IEnumerable<task_qty> rows)
        {
            if (rows != null)
                _db.task_qtys.RemoveRange(rows);
        }

        public void RemoveSubProducts(IEnumerable<sub_product> rows)
        {
            if (rows != null)
                _db.sub_products.RemoveRange(rows);
        }

        public void RemoveTaskLogs(IEnumerable<task_log> rows)
        {
            if (rows != null)
                _db.task_logs.RemoveRange(rows);
        }

        public Task<List<material>> GetAllMaterialsNoTrackingAsync(CancellationToken ct = default)
        {
            return _db.materials
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public Task<List<material>> GetMaterialsByIdsTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default)
        {
            var ids = (materialIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.materials
                .Where(x => ids.Contains(x.material_id))
                .ToListAsync(ct);
        }

        public Task<List<material>> GetMaterialsByIdsNoTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default)
        {
            var ids = (materialIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.materials
                .AsNoTracking()
                .Where(x => ids.Contains(x.material_id))
                .ToListAsync(ct);
        }

        public Task<material?> GetMaterialByIdTrackingAsync(decimal materialId, CancellationToken ct = default)
        {
            var id = (int)materialId;

            return _db.materials
                .FirstOrDefaultAsync(x => x.material_id == id, ct);
        }

        public Task<material?> GetMaterialByIdNoTrackingAsync(int materialId, CancellationToken ct = default)
        {
            return _db.materials
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.material_id == materialId, ct);
        }

        public Task<machine?> GetActiveMachineByCodeTrackingAsync(string machineCode, CancellationToken ct = default)
        {
            var code = (machineCode ?? string.Empty).Trim();

            return _db.machines
                .FirstOrDefaultAsync(x => x.machine_code == code && x.is_active, ct);
        }

        public Task<sub_product?> GetSubProductBySourceTaskIdTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.sub_products
                .FirstOrDefaultAsync(x =>
                    x.source_task_id == taskId &&
                    x.is_active == false &&
                    x.is_imported == false,
                    ct);
        }

        public Task<List<task_qty>> GetTaskQtysTrackingByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_qtys
                .Where(x => x.group_task_id == groupTaskId)
                .ToListAsync(ct);
        }

        public Task<decimal?> GetLatestGroupQtyGoodAsync(int orderId, string processCodeUpper, CancellationToken ct = default)
        {
            var code = (processCodeUpper ?? string.Empty).Trim().ToUpperInvariant();

            return _db.task_qtys
                .AsNoTracking()
                .Where(x =>
                    x.order_id == orderId &&
                    x.process_code != null &&
                    x.process_code.Trim().ToUpper() == code &&
                    x.qty_good > 0)
                .OrderByDescending(x => x.created_at)
                .Select(x => (decimal?)x.qty_good)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetTasksWithProcessTrackingByIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<task>());

            return _db.tasks
                .Include(x => x.process)
                .Where(x => ids.Contains(x.task_id))
                .ToListAsync(ct);
        }

        public Task<List<task_link>> GetActiveTaskLinksByTaskIdNotDoneAsync(int groupTaskId, CancellationToken ct = default)
        {
            return _db.task_links
                .Where(x =>
                    x.group_task_id == groupTaskId &&
                    x.status != "Done")
                .OrderBy(x => x.id)
                .ToListAsync(ct);
        }

        public Task<cost_estimate?> GetAcceptedOrLatestEstimateByRequestAsync(
            int orderRequestId,
            int? acceptedEstimateId,
            CancellationToken ct = default)
        {
            return GetAcceptedOrLatestEstimateAsync(orderRequestId, acceptedEstimateId, ct);
        }

        public Task<List<estimate_config>> GetPlanningConfigsAsync(CancellationToken ct = default)
        {
            return _db.estimate_config
                .AsNoTracking()
                .Where(x => x.config_group == "planning")
                .OrderByDescending(x => x.updated_at)
                .ToListAsync(ct);
        }

        public List<estimate_config> GetPlanningConfigs()
        {
            return _db.estimate_config
                .AsNoTracking()
                .Where(x => x.config_group == "planning")
                .OrderByDescending(x => x.updated_at)
                .ToList();
        }

        public Task<production_calendar?> GetCalendarByDateAsync(DateTime date, CancellationToken ct = default)
        {
            var d = date.Date;

            return _db.production_calendars
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.calendar_date == d, ct);
        }

        public production_calendar? GetCalendarByDate(DateTime date)
        {
            var d = date.Date;

            return _db.production_calendars
                .AsNoTracking()
                .FirstOrDefault(x => x.calendar_date == d);
        }

        /// <summary>
        /// Nạp trước toàn bộ lịch (ngày lễ / ngày nghỉ) trong một khoảng ngày.
        /// Dùng cho scheduler để tránh 1 roundtrip DB cho mỗi lần kiểm tra 1 ngày.
        /// </summary>
        public Task<List<production_calendar>> GetCalendarRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken ct = default)
        {
            var from = fromDate.Date;
            var to = toDate.Date;

            if (to < from)
                return Task.FromResult(new List<production_calendar>());

            return _db.production_calendars
                .AsNoTracking()
                .Where(x => x.calendar_date >= from && x.calendar_date <= to)
                .ToListAsync(ct);
        }

        public Task<order?> GetOrderNoTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<user?> GetUserByUsernameAsync(string username, CancellationToken ct = default)
        {
            return _db.users
                .FirstOrDefaultAsync(x => x.username == username, ct);
        }

        public async Task AddUsersAsync(IEnumerable<user> users)
        {
            await _db.users.AddRangeAsync(users);
        }

        public async Task<List<string?>> GetProdMethodsByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return new List<string?>();

            return await _db.productions
                .AsNoTracking()
                .Where(x => ids.Contains(x.prod_id))
                .Select(x => x.prod_method)
                .ToListAsync(ct);
        }

        public Task<bool> TaskExistsAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .AnyAsync(x => x.task_id == taskId, ct);
        }

        public Task<TaskLiteRow?> GetTaskLiteAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Where(x => x.task_id == taskId)
                .Select(x => new TaskLiteRow
                {
                    task_id = x.task_id,
                    prod_id = x.prod_id,
                    name = x.name
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetAllTasksLiteAsync(CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public Task<order_request?> GetRequestByIdAsync(int requestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == requestId, ct);
        }

        public Task<cost_estimate?> GetActiveEstimateByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.order_request_id == orderRequestId &&
                    x.is_active,
                    ct);
        }

        public Task<payment?> GetLatestPendingPayOsPaymentByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .Where(x =>
                    x.order_request_id == orderRequestId &&
                    x.provider == "PAYOS" &&
                    x.status == "PENDING")
                .OrderByDescending(x => x.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<quote?> GetQuoteTrackingByIdRequestEstimateAsync(
            int quoteId,
            int orderRequestId,
            int estimateId,
            CancellationToken ct = default)
        {
            return _db.quotes
                .FirstOrDefaultAsync(x =>
                    x.quote_id == quoteId &&
                    x.order_request_id == orderRequestId &&
                    x.estimate_id == estimateId,
                    ct);
        }

        public Task<quote?> GetLatestQuoteTrackingAsync(int orderRequestId, int estimateId, CancellationToken ct = default)
        {
            return _db.quotes
                .Where(x =>
                    x.order_request_id == orderRequestId &&
                    x.estimate_id == estimateId)
                .OrderByDescending(x => x.quote_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task AddQuoteAsync(quote entity)
            => _db.quotes.AddAsync(entity).AsTask();

        public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action)
            => ExecuteInTransactionAsync(action, CancellationToken.None);

        public Task<cost_estimate?> GetEstimateWithTrackingForPaymentAsync(
            int estimateId,
            int orderRequestId,
            CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.estimate_id == estimateId &&
                    x.order_request_id == orderRequestId &&
                    x.is_active,
                    ct);
        }

        public Task<production?> GetLatestProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetOrderItemProcessCsvNoTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .Select(x => x.production_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetTasksWithProcessNoTrackingByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x => x.prod_id == prodId)
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task<bool> IsGroupTaskByTaskIdAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.prod)
                .AnyAsync(x =>
                    x.task_id == taskId &&
                    x.prod != null &&
                    x.prod.prod_kind == "GROUP", ct);
        }

        public Task<task?> GetTaskWithProdNoTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.prod)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetTaskWithProcessTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .Include(x => x.process)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetTaskWithProcessNoTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetPreviousGroupTaskAsync(int prodId, int excludeTaskId, int beforeSeq, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id == prodId &&
                    x.task_id != excludeTaskId &&
                    x.seq_num.HasValue &&
                    x.seq_num.Value < beforeSeq)
                .OrderByDescending(x => x.seq_num)
                .ThenByDescending(x => x.task_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<SubProductOrderShapeRow?> GetSubProductOrderShapeAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from oi in _db.order_items.AsNoTracking()
                join req0 in _db.order_requests.AsNoTracking()
                    on oi.order_id equals req0.order_id into reqj
                from req0 in reqj.DefaultIfEmpty()
                where oi.order_id == orderId
                orderby oi.item_id
                select new SubProductOrderShapeRow
                {
                    product_type_id = oi.product_type_id,

                    /* Chuan sub_product dung print size cua request. */
                    print_width = req0 != null ? req0.print_width_mm : null,
                    print_length = req0 != null ? req0.print_length_mm : null,

                    /* Fallback khi request chua co print size. */
                    item_width = EF.Property<int?>(oi, "width_mm"),
                    item_length = EF.Property<int?>(oi, "length_mm")
                }
            ).FirstOrDefaultAsync(ct);
        }

        public Task<List<string?>> GetProcessCodesByProdIdOrderedAsync(int prodId, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()
                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()
                where t.prod_id == prodId
                orderby t.seq_num, t.task_id
                select pp != null ? pp.process_code : null
            ).ToListAsync(ct);
        }

        public Task<List<int>> GetActiveMemberOrderIdsAsync(int prodId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .AsNoTracking()
                .Where(x =>
                    x.prod_id == prodId &&
                    x.status == "Active")
                .Select(x => x.order_id)
                .Distinct()
                .ToListAsync(ct);
        }

        public Task<List<order_request>> GetRequestsByOrderIdDescAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .ToListAsync(ct);
        }

        public Task<decimal?> GetLatestRequestQuantityAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .Select(x => (decimal?)x.quantity)
                .FirstOrDefaultAsync(ct);
        }

        public Task<decimal?> GetProdOrderQtyAsync(int prodId, int orderId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .AsNoTracking()
                .Where(x =>
                    x.prod_id == prodId &&
                    x.order_id == orderId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .Select(x => (decimal?)x.qty)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetStartableCandidateTasksAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id == prodId &&
                    (
                        x.status == null ||
                        (
                            x.status.ToUpper() != "FINISHED" &&
                            x.status.ToUpper() != "READY"
                        )
                    ))
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task<decimal?> GetLatestFinishedQtyGoodAsync(int taskId, CancellationToken ct = default)
        {
            return _db.task_logs
                .AsNoTracking()
                .Where(x =>
                    x.task_id == taskId &&
                    x.action_type == "Finished" &&
                    x.qty_good.HasValue &&
                    x.qty_good.Value > 0)
                .OrderByDescending(x => x.log_time ?? DateTime.MinValue)
                .ThenByDescending(x => x.log_id)
                .Select(x => (decimal?)x.qty_good!.Value)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<int>> GetTaskIdsByOrderAndProcessAsync(int orderId, string processCodeUpper, CancellationToken ct = default)
        {
            var code = (processCodeUpper ?? string.Empty).Trim().ToUpperInvariant();

            return (
                from t in _db.tasks.AsNoTracking()

                join p in _db.productions.AsNoTracking()
                    on t.prod_id equals p.prod_id

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where p.order_id == orderId
                      && p.status != "Cancelled"
                      && pp != null
                      && pp.process_code != null
                      && pp.process_code.Trim().ToUpper() == code

                select t.task_id
            )
            .Distinct()
            .ToListAsync(ct);
        }

        public Task<List<int>> GetTaskIdsByProdAndProcessAsync(int prodId, string processCodeUpper, CancellationToken ct = default)
        {
            var code = (processCodeUpper ?? string.Empty).Trim().ToUpperInvariant();

            return (
                from t in _db.tasks.AsNoTracking()

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where t.prod_id == prodId
                      && pp != null
                      && pp.process_code != null
                      && pp.process_code.Trim().ToUpper() == code

                select t.task_id
            )
            .Distinct()
            .ToListAsync(ct);
        }

        public Task<List<FinishedLogRow>> GetFinishedLogRowsByTaskIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<FinishedLogRow>());

            return _db.task_logs
                .AsNoTracking()
                .Where(x =>
                    x.task_id.HasValue &&
                    ids.Contains(x.task_id.Value) &&
                    x.action_type == "Finished" &&
                    x.qty_good.HasValue &&
                    x.qty_good.Value > 0)
                .Select(x => new FinishedLogRow
                {
                    task_id = x.task_id!.Value,
                    qty_good = x.qty_good!.Value,
                    log_time = x.log_time,
                    log_id = x.log_id
                })
                .ToListAsync(ct);
        }

        public Task<List<TaskFlowRefRow>> GetTaskFlowRefItemsByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x => x.prod_id == prodId)
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .Select(x => new TaskFlowRefRow
                {
                    task_id = x.task_id,
                    seq_num = x.seq_num,
                    process_code = x.process != null ? x.process.process_code : null,
                    process_name = x.process != null ? x.process.process_name : null
                })
                .ToListAsync(ct);
        }

        public Task<List<FinishedUsageLogRow>> GetFinishedMaterialUsageLogsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<FinishedUsageLogRow>());

            return _db.task_logs
                .AsNoTracking()
                .Where(x =>
                    x.task_id.HasValue &&
                    ids.Contains(x.task_id.Value) &&
                    x.action_type == "Finished")
                .OrderByDescending(x => x.log_time)
                .ThenByDescending(x => x.log_id)
                .Select(x => new FinishedUsageLogRow
                {
                    task_id = x.task_id,
                    material_usage_json = x.material_usage_json
                })
                .ToListAsync(ct);
        }

        public Task<bool> AnyTaskLogExistsAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(false);

            return _db.task_logs
                .AsNoTracking()
                .AnyAsync(x =>
                    x.task_id.HasValue &&
                    ids.Contains(x.task_id.Value),
                    ct);
        }

        public Task<List<task_log>> GetFinishedLogsTrackingAsync(int taskId, CancellationToken ct = default)
        {
            return _db.task_logs
                .Where(x =>
                    x.task_id == taskId &&
                    x.action_type == "Finished")
                .OrderBy(x => x.log_time)
                .ToListAsync(ct);
        }

        public Task<List<order_request>> GetRequestsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .Where(x => x.order_id == orderId)
                .ToListAsync(ct);
        }

        public Task<List<int>> GetNonCancelledMemberOrderIdsAsync(int prodId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .AsNoTracking()
                .Where(x =>
                    x.prod_id == prodId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .Select(x => x.order_id)
                .Distinct()
                .ToListAsync(ct);
        }

        public Task<List<task>> GetDownstreamTasksAsync(IEnumerable<int> prodIds, int afterSeq, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<task>());

            return _db.tasks
                .Include(x => x.process)
                .Where(x =>
                    x.prod_id.HasValue &&
                    ids.Contains(x.prod_id.Value) &&
                    x.seq_num.HasValue &&
                    x.seq_num.Value > afterSeq)
                .OrderBy(x => x.prod_id)
                .ThenBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .ToListAsync(ct);
        }

        public Task<List<sub_product>> GetPendingSubProductsBySourceTaskAsync(
            int taskId,
            IReadOnlyCollection<int> finishLogIds,
            CancellationToken ct = default)
        {
            var query = _db.sub_products
                .Where(x =>
                    x.source_task_id == taskId &&
                    x.is_active == false &&
                    x.is_imported == false);

            if (finishLogIds != null && finishLogIds.Count > 0)
            {
                var logIds = finishLogIds.Distinct().ToList();

                query = query.Where(x =>
                    x.source_task_log_id == null ||
                    logIds.Contains(x.source_task_log_id.Value));
            }

            return query.ToListAsync(ct);
        }

        public Task<production?> GetProductionByProdIdAndOrderIdTrackingAsync(int prodId, int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .FirstOrDefaultAsync(x =>
                    x.prod_id == prodId &&
                    x.order_id == orderId,
                    ct);
        }

        public Task<production?> GetLatestSingleSubProductionByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .Where(x =>
                    x.order_id == orderId &&
                    x.prod_kind == "SINGLE" &&
                    x.prod_method == "SUB")
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<task>> GetSubProductTakenTasksTrackingAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .Where(x =>
                    x.prod_id == prodId &&
                    x.is_taken_sub_product == true)
                .ToListAsync(ct);
        }

        public Task<List<task_log>> GetSubProductAutoFinishLogsTrackingAsync(IEnumerable<int> taskIds, CancellationToken ct = default)
        {
            var ids = (taskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<task_log>());

            return _db.task_logs
                .Where(x =>
                    x.task_id.HasValue &&
                    ids.Contains(x.task_id.Value) &&
                    x.action_type == "Finished" &&
                    x.scanned_code != null &&
                    x.scanned_code.StartsWith("SUB_PRODUCT-"))
                .ToListAsync(ct);
        }

        public Task<bool> HasRealFinishLogAsync(int taskId, CancellationToken ct = default)
        {
            return _db.task_logs
                .AsNoTracking()
                .AnyAsync(x =>
                    x.task_id == taskId &&
                    x.action_type == "Finished" &&
                    (
                        x.scanned_code == null ||
                        !x.scanned_code.StartsWith("SUB_PRODUCT-")
                    ),
                    ct);
        }

        public Task<bool> HasSubProductAutoLogAsync(int taskId, CancellationToken ct = default)
        {
            return _db.task_logs
                .AsNoTracking()
                .AnyAsync(x =>
                    x.task_id == taskId &&
                    x.action_type == "Finished" &&
                    x.scanned_code != null &&
                    x.scanned_code.StartsWith("SUB_PRODUCT-"),
                    ct);
        }

        public Task<List<material>> GetAllMaterialsTrackingAsync(CancellationToken ct = default)
        {
            return _db.materials.ToListAsync(ct);
        }

        public Task<List<sub_product>> GetCompatibleSubProductCandidatesAsync(
            int productTypeId,
            int? width,
            int? length,
            CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .Include(x => x.product_type)
                .Where(x =>
                    x.is_active == true &&
                    x.is_imported == true &&
                    x.quantity > 0 &&
                    x.product_type_id == productTypeId &&
                    x.width == width &&
                    x.length == length)
                .OrderByDescending(x => x.quantity)
                .ThenByDescending(x => x.updated_at)
                .ThenByDescending(x => x.id)
                .ToListAsync(ct);
        }

        public async Task<cost_estimate?> GetAcceptedOrLatestEstimateWithTrackingAsync(
            int orderRequestId,
            int? acceptedEstimateId,
            CancellationToken ct = default)
        {
            if (acceptedEstimateId.HasValue && acceptedEstimateId.Value > 0)
            {
                var accepted = await _db.cost_estimates
                    .FirstOrDefaultAsync(x =>
                        x.estimate_id == acceptedEstimateId.Value &&
                        x.order_request_id == orderRequestId,
                        ct);

                if (accepted != null)
                    return accepted;
            }

            return await _db.cost_estimates
                .Where(x => x.order_request_id == orderRequestId)
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<production?> GetLatestPendingSingleShellByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .Where(x =>
                    x.order_id == orderId &&
                    x.end_date == null &&
                    (x.prod_kind == null || x.prod_kind == "SINGLE"))
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<int?> GetProductTypeIdByCodeOrNameAsync(string codeOrName, CancellationToken ct = default)
        {
            var key = (codeOrName ?? string.Empty).Trim();

            return _db.product_types
                .AsNoTracking()
                .Where(x =>
                    x.is_active == true &&
                    (x.code == key || x.name == key))
                .Select(x => (int?)x.product_type_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<DateTime?> GetMaxPlannedEndTimeAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Where(x => x.prod_id == prodId)
                .MaxAsync(x => x.planned_end_time, ct);
        }

        public Task<DateTime?> GetMinPlannedStartTimeAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Where(x => x.prod_id == prodId)
                .MinAsync(x => x.planned_start_time, ct);
        }

        public Task<List<prod_order>> GetActiveProdOrdersTrackingAsync(int prodId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .Where(x =>
                    x.prod_id == prodId &&
                    x.status == "Active")
                .OrderBy(x => x.order_id)
                .ToListAsync(ct);
        }

        public Task<bool> ExistsOutboundStockMoveAsync(string refDoc, CancellationToken ct = default)
        {
            return _db.stock_moves
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ref_doc == refDoc &&
                    x.type == "OUT" &&
                    x.material_id != null,
                    ct);
        }

        public async Task<List<bom>> GetBomsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return await _db.boms
                .Where(x =>
                    x.order_item_id.HasValue &&
                    _db.order_items.Any(oi => oi.item_id == x.order_item_id.Value && oi.order_id == orderId))
                .OrderBy(x => x.bom_id)
                .ToListAsync(ct);
        }

        public Task<bool> ExistsOutboundSubProductStockMoveAsync(string refDoc, int subProductId, CancellationToken ct = default)
        {
            return _db.stock_moves
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ref_doc == refDoc &&
                    x.type == "OUT" &&
                    x.sub_product_id == subProductId,
                    ct);
        }

        public Task<sub_product?> GetSubProductEntityByIdNoTrackingAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.id == subProductId, ct);
        }

        public Task<List<stock_move>> GetOutboundStockMovesAsync(string refDoc, CancellationToken ct = default)
        {
            return _db.stock_moves
                .AsNoTracking()
                .Where(x => x.ref_doc == refDoc && x.type == "OUT")
                .OrderBy(x => x.move_id)
                .ToListAsync(ct);
        }

        public Task<List<production>> GetNonCancelledSplitProductionsByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<production>());

            return _db.productions
                .Where(x =>
                    x.order_id.HasValue &&
                    ids.Contains(x.order_id.Value) &&
                    x.prod_kind == "SPLIT" &&
                    x.status != "Cancelled")
                .ToListAsync(ct);
        }

        public Task<string?> GetActiveGroupIssueFileByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from po in _db.prod_orders.AsNoTracking()
                join gp in _db.productions.AsNoTracking()
                    on po.prod_id equals gp.prod_id
                where po.order_id == orderId
                      && po.status == "Active"
                      && gp.prod_kind == "GROUP"
                      && gp.status != "Cancelled"
                      && gp.sub_product_issue_file != null
                      && gp.sub_product_issue_file != ""
                orderby gp.prod_id descending
                select gp.sub_product_issue_file
            ).FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetOrderStatusTextAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .Select(x => x.status)
                .FirstOrDefaultAsync(ct);
        }

        public Task<bool> IsOrderProcessFinishedByDirectTaskAsync(int orderId, string processCodeUpper, CancellationToken ct = default)
        {
            var code = (processCodeUpper ?? string.Empty).Trim().ToUpperInvariant();

            return (
                from t in _db.tasks.AsNoTracking()

                join p in _db.productions.AsNoTracking()
                    on t.prod_id equals p.prod_id

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where p.order_id == orderId
                      && p.status != "Cancelled"
                      && pp != null
                      && pp.process_code != null
                      && pp.process_code.Trim().ToUpper() == code
                      && (
                            t.end_time != null ||
                            (t.status != null && t.status.Trim().ToUpper() == "FINISHED")
                         )

                select t.task_id
            ).AnyAsync(ct);
        }

        public Task<bool> IsOrderProcessFinishedByGroupTaskAsync(int orderId, string processCodeUpper, CancellationToken ct = default)
        {
            var code = (processCodeUpper ?? string.Empty).Trim().ToUpperInvariant();

            return (
                from link in _db.task_links.AsNoTracking()

                join gt in _db.tasks.AsNoTracking()
                    on link.group_task_id equals gt.task_id

                where link.order_id == orderId
                      && link.process_code != null
                      && link.process_code.Trim().ToUpper() == code
                      && (link.status == null || link.status.Trim().ToUpper() != "CANCELLED")
                      && (
                            gt.end_time != null ||
                            (gt.status != null && gt.status.Trim().ToUpper() == "FINISHED")
                         )
                      && _db.task_qtys.AsNoTracking().Any(q =>
                            q.group_task_id == link.group_task_id &&
                            q.order_id == orderId &&
                            q.process_code != null &&
                            q.process_code.Trim().ToUpper() == code &&
                            q.qty_good > 0)

                select link.id
            ).AnyAsync(ct);
        }

        public Task<List<SubProductionRefRow>> GetSubProductionsWithSubIdByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x =>
                    x.order_id == orderId &&
                    x.sub_product_id.HasValue &&
                    x.sub_product_id.Value > 0 &&
                    (x.prod_method == "SUB" || x.prod_method == "BOTH") &&
                    x.status != "Cancelled")
                .Select(x => new SubProductionRefRow
                {
                    prod_id = x.prod_id,
                    sub_id = x.sub_product_id!.Value
                })
                .ToListAsync(ct);
        }

        public Task<bool> ExistsSubProductIssueAsync(int prodId, int subProductId, CancellationToken ct = default)
        {
            var refDoc = $"PROD-BTP-ISSUE-{prodId}";

            return _db.stock_moves
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ref_doc == refDoc &&
                    x.type == "OUT" &&
                    x.sub_product_id == subProductId,
                    ct);
        }

        public Task<OrderContractBaseRow?> GetOrderContractBaseAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .Select(x => new OrderContractBaseRow
                {
                    order_id = x.order_id,
                    code = x.code,
                    quote_id = x.quote_id
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<RequestContractRow>> GetRequestContractRowsAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .Select(x => new RequestContractRow
                {
                    order_request_id = x.order_request_id,
                    quote_id = x.quote_id,
                    accepted_estimate_id = x.accepted_estimate_id
                })
                .ToListAsync(ct);
        }

        public Task<List<int>> GetEstimateIdsByQuoteIdsAsync(IEnumerable<int> quoteIds, CancellationToken ct = default)
        {
            var ids = (quoteIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<int>());

            return _db.quotes
                .AsNoTracking()
                .Where(x => ids.Contains(x.quote_id))
                .Select(x => x.estimate_id)
                .Distinct()
                .ToListAsync(ct);
        }

        public Task<List<ContractEstimateRow>> GetContractEstimateRowsAsync(
            IEnumerable<int> requestIds,
            IEnumerable<int> estimateIds,
            CancellationToken ct = default)
        {
            var reqIds = (requestIds ?? Enumerable.Empty<int>()).Distinct().ToList();
            var estIds = (estimateIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (reqIds.Count == 0 && estIds.Count == 0)
                return Task.FromResult(new List<ContractEstimateRow>());

            return _db.cost_estimates
                .AsNoTracking()
                .Where(x =>
                    reqIds.Contains(x.order_request_id) ||
                    estIds.Contains(x.estimate_id))
                .Select(x => new ContractEstimateRow
                {
                    estimate_id = x.estimate_id,
                    order_request_id = x.order_request_id,
                    is_active = x.is_active,
                    created_at = x.created_at,
                    consultant_contract_path = x.consultant_contract_path,
                    customer_signed_contract_path = x.customer_signed_contract_path
                })
                .ToListAsync(ct);
        }

        public async Task<cost_estimate?> GetAcceptedOrLatestEstimateByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            var req = await _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .FirstOrDefaultAsync(ct);

            if (req == null)
                return null;

            return await GetAcceptedOrLatestEstimateAsync(
                req.order_request_id,
                req.accepted_estimate_id,
                ct);
        }

        public Task<int?> GetLatestRequestQuantityValueAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .Select(x => x.quantity)
                .FirstOrDefaultAsync(ct);
        }

        public Task<decimal> SumEstimateProcessCostAsync(
            int estimateId,
            IReadOnlyCollection<string> processCodesUpper,
            CancellationToken ct = default)
        {
            var codes = (processCodesUpper ?? Array.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            if (codes.Count == 0)
                return Task.FromResult(0m);

            return _db.cost_estimate_processes
                .AsNoTracking()
                .Where(x => x.estimate_id == estimateId)
                .Where(x => codes.Contains(x.process_code.Trim().ToUpper()))
                .SumAsync(x => x.total_cost, ct);
        }
    }
}
