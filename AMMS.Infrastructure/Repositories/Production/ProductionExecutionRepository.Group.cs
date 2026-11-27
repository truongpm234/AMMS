using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn phục vụ ghép lô sản xuất (GroupProductionService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<int>> GetGroupableSingleOrderIdsAsync(CancellationToken ct = default)
        {
            return (
                from o in _db.orders.AsNoTracking()
                join pr in _db.productions.AsNoTracking()
                    on o.order_id equals pr.order_id

                where pr.prod_kind == "SINGLE"
                      && pr.status == "Pending"
                      && o.status == "Pending"
                      && o.layout_confirmed
                      && o.is_production_ready
                      && o.delivery_date != null

                      /* Chưa có task nào cho production SINGLE này. */
                      && !_db.tasks.Any(t => t.prod_id == pr.prod_id)

                      && pr.planned_start_date == null
                      && pr.planned_end_date == null

                      /* Order chưa thuộc một GROUP production đang mở. */
                      && !_db.prod_orders.Any(po =>
                            po.order_id == o.order_id &&
                            po.status == "Active" &&
                            _db.productions.Any(g =>
                                g.prod_id == po.prod_id &&
                                g.prod_kind == "GROUP" &&
                                g.status != "Cancelled" &&
                                g.status != "Completed"))

                select o.order_id
            )
            .Distinct()
            .ToListAsync(ct);
        }

        public Task<List<int>> GetAlreadyGroupedOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<int>());

            return _db.prod_orders
                .AsNoTracking()
                .Where(x => ids.Contains(x.order_id) && x.status == "Active")
                .Where(x => _db.productions.Any(p =>
                    p.prod_id == x.prod_id &&
                    p.prod_kind == "GROUP" &&
                    p.status != "Cancelled" &&
                    p.status != "Completed"))
                .Select(x => x.order_id)
                .Distinct()
                .ToListAsync(ct);
        }

        public Task<List<GroupMemberOrderDtoRow>> GetActiveMemberOrdersForGroupAsync(int groupProdId, CancellationToken ct = default)
        {
            return (
                from po in _db.prod_orders.AsNoTracking()
                join o in _db.orders.AsNoTracking() on po.order_id equals o.order_id
                where po.prod_id == groupProdId && po.status == "Active"
                orderby po.id
                select new GroupMemberOrderDtoRow
                {
                    order_id = po.order_id,
                    order_code = o.code,
                    single_prod_id = po.single_prod_id ?? 0,
                    qty = po.qty,
                    status = o.status
                }
            ).ToListAsync(ct);
        }

        public Task<List<GroupTaskQtyAllocationRow>> GetTaskQtyAllocationsAsync(IEnumerable<int> groupTaskIds, CancellationToken ct = default)
        {
            var ids = (groupTaskIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<GroupTaskQtyAllocationRow>());

            return (
                from tq in _db.task_qtys.AsNoTracking()
                join o in _db.orders.AsNoTracking() on tq.order_id equals o.order_id
                where ids.Contains(tq.group_task_id)
                select new GroupTaskQtyAllocationRow
                {
                    group_task_id = tq.group_task_id,
                    order_id = tq.order_id,
                    order_code = o.code,
                    single_task_id = tq.single_task_id,
                    qty_good = tq.qty_good,
                    output_json = tq.output_json
                }
            ).ToListAsync(ct);
        }

        public Task<List<string>> GetFinishedSubProductProcessCodesAsync(int singleProdId, CancellationToken ct = default)
        {
            var reasonKeyword = "bán thành phẩm";

            return (
                from t in _db.tasks.AsNoTracking()

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where t.prod_id == singleProdId &&
                      (
                          t.is_taken_sub_product == true ||
                          (
                              t.reason != null &&
                              t.reason.ToLower().Contains(reasonKeyword)
                          )
                      ) &&
                      (
                          t.status == "Finished" ||
                          t.end_time != null
                      )

                orderby t.seq_num, t.task_id

                select pp != null ? pp.process_code! : t.name!
            ).ToListAsync(ct);
        }

        public async Task<Dictionary<int, production>> GetProductionsDictByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return new Dictionary<int, production>();

            return await _db.productions
                .AsNoTracking()
                .Where(x => ids.Contains(x.prod_id))
                .ToDictionaryAsync(x => x.prod_id, ct);
        }

        public async Task<List<GroupSplitProductionRow>> GetSplitProductionsAfterGroupAsync(
            IEnumerable<int> orderIds,
            DateTime? groupEnd,
            CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return new List<GroupSplitProductionRow>();

            var prods = await _db.productions
                .AsNoTracking()
                .Where(x =>
                    x.order_id.HasValue &&
                    ids.Contains(x.order_id.Value) &&
                    x.prod_kind == "SPLIT" &&
                    x.status != "Cancelled")
                .Where(x =>
                    groupEnd == null ||
                    x.planned_start_date == null ||
                    x.planned_start_date >= groupEnd)
                .OrderBy(x => x.order_id)
                .ThenBy(x => x.planned_start_date)
                .ThenBy(x => x.prod_id)
                .ToListAsync(ct);

            return prods
                .Select(x => new GroupSplitProductionRow { Production = x })
                .ToList();
        }

        public Task<List<TaskConfirmSubRow>> GetTaskConfirmSubRowsAsync(int singleProdId, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where t.prod_id == singleProdId

                select new TaskConfirmSubRow
                {
                    process_code = pp != null ? pp.process_code : t.name,
                    status = t.status,
                    end_time = t.end_time,
                    is_taken_sub_product = t.is_taken_sub_product,
                    reason = t.reason
                }
            ).ToListAsync(ct);
        }

        public Task<List<PreviousStageTaskRef>> GetDirectPreviousProcessTasksAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()

                join p in _db.productions.AsNoTracking()
                    on t.prod_id equals p.prod_id

                join pp in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where p.order_id == orderId
                      && p.status != "Cancelled"

                select new PreviousStageTaskRef
                {
                    task_id = t.task_id,
                    prod_id = t.prod_id,
                    prod_kind = p.prod_kind,
                    seq_num = t.seq_num,
                    process_code = pp != null ? pp.process_code : null,
                    process_name = pp != null ? pp.process_name : null,
                    status = t.status,
                    start_time = t.start_time,
                    end_time = t.end_time,
                    created_at = p.created_at
                }
            ).ToListAsync(ct);
        }

        public Task<List<PreviousStageTaskRef>> GetLinkedGroupPreviousProcessTasksAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from tl in _db.task_links.AsNoTracking()

                join gt in _db.tasks.AsNoTracking()
                    on tl.group_task_id equals gt.task_id

                join gp in _db.productions.AsNoTracking()
                    on tl.group_prod_id equals gp.prod_id

                join pp in _db.product_type_processes.AsNoTracking()
                    on gt.process_id equals pp.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where tl.order_id == orderId
                      && gp.status != "Cancelled"

                select new PreviousStageTaskRef
                {
                    task_id = gt.task_id,
                    prod_id = gt.prod_id,
                    prod_kind = gp.prod_kind,
                    seq_num = gt.seq_num,
                    process_code = pp != null ? pp.process_code : tl.process_code,
                    process_name = pp != null ? pp.process_name : null,
                    status = gt.status,
                    start_time = gt.start_time,
                    end_time = gt.end_time,
                    created_at = gp.created_at
                }
            ).ToListAsync(ct);
        }

        public async Task<Dictionary<int, string?>> GetNormalizedProdMethodMapAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return new Dictionary<int, string?>();

            return await _db.productions
                .AsNoTracking()
                .Where(x => ids.Contains(x.prod_id))
                .Select(x => new { x.prod_id, x.prod_method })
                .ToDictionaryAsync(x => x.prod_id, x => x.prod_method, ct);
        }

        public Task<List<ProdMethodTaskRow>> GetProdMethodTaskRowsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = (prodIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<ProdMethodTaskRow>());

            return (
                from t in _db.tasks.AsNoTracking()

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where t.prod_id.HasValue && ids.Contains(t.prod_id.Value)

                select new ProdMethodTaskRow
                {
                    task_id = t.task_id,
                    prod_id = t.prod_id!.Value,
                    process_code = pp != null ? pp.process_code : null,
                    task_name = t.name,
                    status = t.status,
                    start_time = t.start_time,
                    end_time = t.end_time
                }
            ).ToListAsync(ct);
        }

        public Task<List<OrderSingleProdItemRow>> GetOrderSingleProdItemRowsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            if (ids.Count == 0)
                return Task.FromResult(new List<OrderSingleProdItemRow>());

            return (
                from o in _db.orders.AsNoTracking()
                join pr in _db.productions.AsNoTracking()
                    on o.order_id equals pr.order_id
                join oi0 in _db.order_items.AsNoTracking()
                    on o.order_id equals oi0.order_id into oij
                from oi in oij
                    .OrderBy(x => x.item_id)
                    .Take(1)
                    .DefaultIfEmpty()
                where ids.Contains(o.order_id)
                      && pr.prod_kind == "SINGLE"
                select new OrderSingleProdItemRow
                {
                    Order = o,
                    SingleProd = pr,
                    Item = oi
                }
            ).ToListAsync(ct);
        }
    }
}
