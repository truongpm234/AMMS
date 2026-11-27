using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// CÃ¡c truy váº¥n "shaped" (projection) phá»¥c vá»¥ láº­p lá»‹ch sáº£n xuáº¥t vÃ  job tá»± Ä‘á»™ng start.
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<ProductionDueRow>> GetDueScheduledProductionsAsync(DateTime now, CancellationToken ct = default)
        {
            return (
                from p in _db.productions.AsNoTracking()

                join o0 in _db.orders.AsNoTracking()
                    on p.order_id equals (int?)o0.order_id into oj
                from o in oj.DefaultIfEmpty()

                where p.end_date == null
                      && p.actual_start_date == null
                      && p.planned_start_date != null
                      && p.planned_start_date <= now
                      && p.status == "Scheduled"

                      /*
                       * SINGLE/SPLIT cÃ³ order_id: pháº£i check order Ä‘Ã£ confirm layout vÃ  ready.
                       * GROUP khÃ´ng cÃ³ order_id: service sáº½ tá»± check member orders trong prod_orders.
                       */
                      && (
                            (
                                p.order_id != null
                                && o != null
                                && o.layout_confirmed == true
                                && o.is_production_ready == true
                            )
                            ||
                            (
                                p.order_id == null
                                && p.prod_kind == "GROUP"
                            )
                         )

                orderby p.planned_start_date, p.prod_id

                select new ProductionDueRow
                {
                    ProdId = p.prod_id,
                    OrderId = p.order_id,
                    ProdKind = p.prod_kind,
                    ProductionCode = p.code,
                    PlannedStart = p.planned_start_date,
                    ProductionStatus = p.status,
                    OrderStatus = o != null ? o.status : null,
                    LayoutConfirmed = o != null ? o.layout_confirmed : null,
                    IsProductionReady = o != null ? o.is_production_ready : null
                }
            ).ToListAsync(ct);
        }

        public Task<ProductionPlanningRow?> GetPlanningRowByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from o in _db.orders.AsNoTracking()
                where o.order_id == orderId

                let firstItem = _db.order_items.AsNoTracking()
                    .Where(i => i.order_id == o.order_id)
                    .OrderBy(i => i.item_id)
                    .Select(i => new
                    {
                        i.production_process,
                        i.quantity,
                        i.length_mm,
                        i.width_mm,
                        i.height_mm
                    })
                    .FirstOrDefault()

                join q in _db.quotes.AsNoTracking() on o.quote_id equals q.quote_id into qj
                from q in qj.DefaultIfEmpty()

                join r in _db.order_requests.AsNoTracking() on q.order_request_id equals r.order_request_id into rj
                from r in rj.DefaultIfEmpty()

                select new ProductionPlanningRow
                {
                    order_id = o.order_id,
                    order_date = o.order_date,
                    order_delivery_date = o.delivery_date,
                    order_request_id = (int?)r.order_request_id,
                    accepted_estimate_id = (int?)r.accepted_estimate_id,
                    request_qty = (int?)r.quantity,
                    request_delivery_date = (DateTime?)r.delivery_date,
                    number_of_plates = (int?)r.number_of_plates,
                    is_one_side_box = (bool?)r.is_one_side_box,
                    product_length_mm = (int?)r.product_length_mm,
                    product_width_mm = (int?)r.product_width_mm,
                    product_height_mm = (int?)r.product_height_mm,
                    first_item_process = firstItem != null ? firstItem.production_process : null,
                    first_item_qty = firstItem != null ? (int?)firstItem.quantity : null,
                    first_item_length = firstItem != null ? firstItem.length_mm : null,
                    first_item_width = firstItem != null ? firstItem.width_mm : null,
                    first_item_height = firstItem != null ? firstItem.height_mm : null
                }
            ).FirstOrDefaultAsync(ct);
        }

        public Task<ProductionPlanningInfo?> GetLatestProductionPlanningInfoAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .Select(x => new ProductionPlanningInfo
                {
                    prod_method = x.prod_method,
                    sub_product_id = x.sub_product_id,
                    sub_product_used_qty = x.sub_product_used_qty,
                    nvl_qty = x.nvl_qty
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<string?> GetSubProductProcessBySubProductIdAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .Where(x => x.id == subProductId)
                .Select(x => x.product_process)
                .FirstOrDefaultAsync(ct);
        }

        public Task<est_plan?> GetEstimatePlanningInfoAsync(int estimateId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.estimate_id == estimateId)
                .Select(x => new est_plan
                {
                    EstimateId = x.estimate_id,
                    SheetsTotal = x.sheets_total,
                    SheetsRequired = x.sheets_required,
                    NUp = x.n_up,
                    TotalAreaM2 = x.total_area_m2
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<production>> GetOpenNonGroupProductionsByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x =>
                    x.order_id == orderId &&
                    x.end_date == null &&
                    (x.prod_kind == null || x.prod_kind != "GROUP"))
                .OrderByDescending(x => x.prod_id)
                .ToListAsync(ct);
        }

        public Task<int?> GetLatestOpenProductionIdByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId && x.end_date == null)
                .OrderByDescending(x => x.prod_id)
                .Select(x => (int?)x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<bool> HasTasksAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .AnyAsync(x => x.prod_id == prodId, ct);
        }

        public Task<int> GetProductTypeIdByCodeAsync(string? productTypeCode, CancellationToken ct = default)
        {
            var code = (productTypeCode ?? string.Empty).Trim();

            return _db.product_types
                .AsNoTracking()
                .Where(x => x.code == code)
                .Select(x => x.product_type_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<order_item?> GetFirstOrderItemAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<task?> GetTaskWithProcessAndProdAsync(int taskId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Include(x => x.prod)
                .FirstOrDefaultAsync(x => x.task_id == taskId, ct);
        }

        public Task<task?> GetFirstTaskWithProcessByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .AsNoTracking()
                .Include(x => x.process)
                .Where(x => x.prod_id == prodId)
                .OrderBy(x => x.seq_num)
                .ThenBy(x => x.task_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<bool> SubProductExistsAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .AnyAsync(x => x.id == subProductId, ct);
        }

        public Task<string?> GetFirstTaskProcessCodeAsync(int prodId, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()
                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()
                where t.prod_id == prodId
                orderby t.seq_num, t.task_id
                select pp != null ? pp.process_code : t.name
            ).FirstOrDefaultAsync(ct);
        }

        public async Task<List<string?>> GetProductionProcessCodesAsync(int prodId, CancellationToken ct = default)
        {
            return await (
                from t in _db.tasks.AsNoTracking()

                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()

                where t.prod_id == prodId

                orderby t.seq_num, t.task_id

                select pp != null ? pp.process_code : null
            ).ToListAsync(ct);
        }
    }
}
