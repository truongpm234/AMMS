using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn LINQ/EF Core cho aggregate production (bảng productions, prod_orders).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<production?> GetProductionWithTrackingByIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.productions
                .FirstOrDefaultAsync(x => x.prod_id == prodId, ct);
        }

        public Task<production?> GetProductionTrackedByIdAsync(int prodId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .FirstOrDefaultAsync(x => x.prod_id == prodId, ct);
        }

        public Task<production?> GetProductionByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<production?> GetLatestProductionByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<production>> GetGroupProductionsAsync(CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.prod_kind == "GROUP")
                .ToListAsync(ct);
        }

        public Task<List<production>> GetProductionsInProgressAsync(CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x =>
                    (x.status == "InProcessing" || x.status == "InProduction") &&
                    x.end_date == null)
                .ToListAsync(ct);
        }

        public Task<List<production>> GetProductionsByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = prodIds?.Distinct().ToList() ?? new List<int>();

            return _db.productions
                .AsNoTracking()
                .Where(x => ids.Contains(x.prod_id))
                .ToListAsync(ct);
        }

        public Task<List<production>> GetProductionsByTaskIdAsync(int taskId, CancellationToken ct = default)
        {
            return (
                from p in _db.productions.AsNoTracking()
                join t in _db.tasks.AsNoTracking() on p.prod_id equals t.prod_id
                where t.task_id == taskId
                select p
            ).ToListAsync(ct);
        }

        public Task<List<production>> GetProductionsByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = orderIds?.Distinct().ToList() ?? new List<int>();

            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id.HasValue && ids.Contains(x.order_id.Value))
                .ToListAsync(ct);
        }

        public Task<DateTime?> GetNearestActiveDeliveryDateAsync(CancellationToken ct = default)
        {
            return (
                from pr in _db.productions.AsNoTracking()
                join o in _db.orders.AsNoTracking() on pr.order_id equals o.order_id
                where pr.actual_start_date != null
                      && pr.end_date == null
                      && o.delivery_date != null
                orderby o.delivery_date
                select o.delivery_date
            ).FirstOrDefaultAsync(ct);
        }

        // ===================== prod_order =====================

        public Task<List<prod_order>> GetProdOrdersByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default)
        {
            var ids = prodIds?.Distinct().ToList() ?? new List<int>();

            return _db.prod_orders
                .AsNoTracking()
                .Where(x => ids.Contains(x.prod_id))
                .ToListAsync(ct);
        }

        public Task<int> CountActiveProdOrdersAsync(int prodId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .AsNoTracking()
                .CountAsync(x => x.prod_id == prodId && x.status == "Active", ct);
        }

        public Task<prod_order?> GetProdOrderAsync(int prodId, int orderId, CancellationToken ct = default)
        {
            return _db.prod_orders
                .FirstOrDefaultAsync(x => x.prod_id == prodId && x.order_id == orderId, ct);
        }
    }
}
