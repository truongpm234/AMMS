using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn TRACKED (dùng để update) phục vụ lập lịch sản xuất.
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public async Task<order> GetOrderForUpdateLockedAsync(int orderId, CancellationToken ct = default)
        {
            return await _db.orders
                .FromSqlInterpolated($@"
            SELECT *
            FROM ""AMMS_DB"".""orders""
            WHERE order_id = {orderId}
            FOR UPDATE")
                .FirstAsync(ct);
        }

        public Task<production?> GetOpenProductionByIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .FirstOrDefaultAsync(p => p.prod_id == prodId && p.end_date == null, ct);
        }

        public Task<production?> GetLatestOpenProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .Where(p => p.order_id == orderId && p.end_date == null)
                .OrderByDescending(p => p.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<production?> GetLatestSingleOpenProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .Where(x =>
                    x.order_id == orderId &&
                    x.end_date == null &&
                    x.prod_kind == "SINGLE")
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<order?> GetOrderTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsTracking()
                .FirstOrDefaultAsync(o => o.order_id == orderId, ct);
        }

        public Task<List<order>> GetOrdersByIdsTrackingAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = (orderIds ?? Enumerable.Empty<int>()).Distinct().ToList();

            return _db.orders
                .Where(x => ids.Contains(x.order_id))
                .ToListAsync(ct);
        }

        public Task<List<task>> GetTasksTrackingByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.tasks
                .Where(t => t.prod_id == prodId)
                .OrderBy(t => t.seq_num)
                .ThenBy(t => t.task_id)
                .ToListAsync(ct);
        }

        public Task<order_request?> GetRequestTrackingAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == orderRequestId, ct);
        }

        public Task<int?> GetProductTypeIdByExactCodeAsync(string? code, CancellationToken ct = default)
        {
            var ptCode = (code ?? string.Empty).Trim();

            return _db.product_types
                .AsNoTracking()
                .Where(x => x.code == ptCode)
                .Select(x => (int?)x.product_type_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<sub_product?> GetSubProductByIdAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.id == subProductId, ct);
        }

        public Task<OrderRequestSbRow?> GetOrderRequestSchedulingRowAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId)
                .Select(x => new OrderRequestSbRow
                {
                    order_request_id = x.order_request_id,
                    product_type = x.product_type,
                    quantity = x.quantity,
                    order_request_date = x.order_request_date,
                    accepted_estimate_id = x.accepted_estimate_id,
                    delivery_date = x.delivery_date,
                    number_of_plates = x.number_of_plates,
                    is_one_side_box = x.is_one_side_box,
                    product_length_mm = x.product_length_mm,
                    product_width_mm = x.product_width_mm,
                    product_height_mm = x.product_height_mm
                })
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<GroupMemberOrderRow>> GetActiveMemberOrdersAsync(int prodId, CancellationToken ct = default)
        {
            return (
                from po in _db.prod_orders.AsNoTracking()
                join o in _db.orders.AsNoTracking()
                    on po.order_id equals o.order_id
                where po.prod_id == prodId
                      && po.status == "Active"
                select new GroupMemberOrderRow
                {
                    order_id = o.order_id,
                    code = o.code,
                    is_production_ready = o.is_production_ready
                }
            ).ToListAsync(ct);
        }

        public Task<List<QueueTailRow>> GetOlderQueueTailsAsync(int currentOrderId, DateTime currentOrderDate, CancellationToken ct = default)
        {
            return (
                from pr in _db.productions.AsNoTracking()
                join o in _db.orders.AsNoTracking() on pr.order_id equals o.order_id
                where pr.order_id != null
                      && o.order_id != currentOrderId
                      && (
                            o.order_date < currentOrderDate ||
                            (o.order_date == currentOrderDate && o.order_id < currentOrderId)
                         )
                let lastTaskEnd = _db.tasks.AsNoTracking()
                    .Where(t => t.prod_id == pr.prod_id)
                    .Select(t => (DateTime?)t.planned_end_time ?? t.end_time)
                    .OrderByDescending(x => x)
                    .FirstOrDefault()
                select new QueueTailRow
                {
                    queue_tail = lastTaskEnd
                                 ?? pr.planned_start_date
                                 ?? pr.actual_start_date
                                 ?? pr.created_at
                }
            ).ToListAsync(ct);
        }
    }
}
