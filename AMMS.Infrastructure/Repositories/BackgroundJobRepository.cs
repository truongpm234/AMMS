using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories
{
    /// <summary>
    /// Repository cho toàn bộ background job (Hangfire).
    /// Tất cả LINQ/EF Core của Jobs nằm ở đây; Job chỉ còn logic điều phối.
    /// </summary>
    public class BackgroundJobRepository : IBackgroundJobRepository
    {
        private readonly AppDbContext _db;

        public BackgroundJobRepository(AppDbContext db) => _db = db;

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
            => _db.SaveChangesAsync(ct);

        public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
        {
            var strategy = _db.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(() => action(ct));
        }

        // ============ AutoStartProductionJob ============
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
                       * SINGLE/SPLIT có order_id: phải check order đã confirmed layout và ready.
                       * GROUP không có order_id: service sẽ tự check member orders trong prod_orders.
                       */
                      && (
                            (p.order_id != null
                             && o != null
                             && o.layout_confirmed
                             && o.is_production_ready)
                            ||
                            (p.order_id == null && p.prod_kind == "GROUP")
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

        // ============ QuoteExpiryJob ============
        public Task<List<ExpiredQuoteRow>> GetExpiredVerifiedRequestsAsync(DateTime now, CancellationToken ct = default)
        {
            return (
                from req in _db.order_requests.AsNoTracking()
                where (req.process_status == "Verified" || req.process_status == "Waiting")
                      && req.verified_at != null
                      && req.quote_expires_at != null
                      && req.quote_expires_at < now
                      && !_db.payments.Any(p =>
                            p.order_request_id == req.order_request_id
                            && p.provider == "PAYOS"
                            && (p.status == "PAID" || p.status == "SUCCESS"))
                select new ExpiredQuoteRow
                {
                    RequestId = req.order_request_id,
                    VerifiedAt = req.verified_at!.Value,
                    ExpiredAt = req.quote_expires_at!.Value
                }
            ).ToListAsync(ct);
        }

        public Task<order_request?> GetRequestTrackingByIdAsync(int requestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == requestId, ct);
        }

        public Task<List<quote>> GetNonAcceptedQuotesTrackingAsync(int requestId, CancellationToken ct = default)
        {
            return _db.quotes
                .Where(q => q.order_request_id == requestId && q.status != "Accepted")
                .ToListAsync(ct);
        }

        public Task<List<payment>> GetPendingPayOsPaymentsTrackingAsync(int requestId, CancellationToken ct = default)
        {
            return _db.payments
                .Where(p => p.order_request_id == requestId
                            && p.provider == "PAYOS"
                            && p.status == "PENDING")
                .ToListAsync(ct);
        }

        // ============ AutoSendDealAfterVerifiedJob ============
        public Task<List<int>> GetVerifiedDealRequestIdsAsync(DateTime now, CancellationToken ct = default)
        {
            var verifiedBefore = now.AddHours(-24);

            return _db.order_requests
                .AsNoTracking()
                .Where(req =>
                    req.process_status == "Verified" &&
                    req.verified_at != null &&
                    req.verified_at <= verifiedBefore &&
                    req.quote_expires_at != null &&
                    req.quote_expires_at > now &&
                    req.customer_email != null &&
                    req.customer_email != "" &&
                    _db.cost_estimates.Any(est =>
                        est.order_request_id == req.order_request_id &&
                        est.is_active))
                .OrderBy(req => req.verified_at)
                .Select(req => req.order_request_id)
                .ToListAsync(ct);
        }

        // ============ AutoCompleteDeliveredAfter7DaysJob ============
        public Task<List<int>> GetDeliveredOrderIdsBeforeAsync(DateTime cutoff, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .Where(o =>
                    o.confirmed_delivery_at != null &&
                    o.confirmed_delivery_at <= cutoff &&
                    o.status == "Delivery")
                .OrderBy(o => o.confirmed_delivery_at)
                .Select(o => o.order_id)
                .ToListAsync(ct);
        }

        public Task<order?> GetOrderTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsTracking()
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<order_request?> GetRequestTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<production?> GetLatestProductionTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<production>> GetProductionsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsTracking()
                .Where(x => x.order_id == orderId)
                .ToListAsync(ct);
        }

        public async Task<production?> GetProductionForDeliveryEmailAsync(int orderId, CancellationToken ct = default)
        {
            var linkedProdRows = await _db.prod_orders
                .AsNoTracking()
                .Where(x =>
                    x.order_id == orderId &&
                    (x.status == null || x.status.ToUpper() != "CANCELLED"))
                .Select(x => new
                {
                    x.prod_id,
                    x.single_prod_id
                })
                .ToListAsync(ct);

            var linkedProdIds = linkedProdRows
                .Select(x => x.prod_id)
                .Concat(
                    linkedProdRows
                        .Where(x => x.single_prod_id.HasValue)
                        .Select(x => x.single_prod_id!.Value))
                .Distinct()
                .ToList();

            var candidates = await _db.productions
                .AsNoTracking()
                .Where(x =>
                    (x.order_id.HasValue && x.order_id.Value == orderId) ||
                    linkedProdIds.Contains(x.prod_id))
                .ToListAsync(ct);

            if (candidates.Count == 0)
                return null;

            /*
             * Không dùng string.Equals(..., OrdinalIgnoreCase) trong IQueryable.
             * Đã ToListAsync nên đoạn dưới chạy trong memory, an toàn.
             */
            return candidates
                .OrderByDescending(x => string.Equals(x.status, "Delivery", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(x => x.prod_id)
                .FirstOrDefault();
        }

        public Task<order?> GetOrderNoTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<order_request?> GetRequestNoTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.order_request_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<cost_estimate?> GetAcceptedOrLatestEstimateByRequestAsync(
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

        // ============ AutoCancelPendingRequestAfter3DaysJob ============
        public Task<List<int>> GetStalePendingRequestIdsAsync(DateTime cutoff, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .Where(x =>
                    x.order_request_date != null &&
                    x.order_request_date <= cutoff &&
                    x.process_status == "Pending")
                .OrderBy(x => x.order_request_date)
                .Select(x => x.order_request_id)
                .ToListAsync(ct);
        }

        // ============ DeliveryHandoverEmailJob ============
        public Task<DeliveryHandoverData?> GetDeliveryHandoverDataAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .Where(o => o.order_id == orderId)
                .Select(o => new DeliveryHandoverData
                {
                    OrderId = o.order_id,
                    OrderCode = o.code,
                    DeliveryDate = o.delivery_date,
                    TotalAmount = o.total_amount,

                    CustomerName = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.customer_name)
                        .FirstOrDefault(),

                    CustomerEmail = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.customer_email)
                        .FirstOrDefault(),

                    CustomerPhone = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.customer_phone)
                        .FirstOrDefault(),

                    ProductName = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.product_name)
                        .FirstOrDefault(),

                    Quantity = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.quantity)
                        .FirstOrDefault(),

                    DeliveryNote = _db.order_requests
                        .Where(r => r.order_id == orderId)
                        .OrderByDescending(r => r.order_request_id)
                        .Select(r => r.delivery_note)
                        .FirstOrDefault(),

                    PaidAmount = _db.payments
                        .Where(p => p.order_request_id ==
                            _db.order_requests
                                .Where(r => r.order_id == orderId)
                                .OrderByDescending(r => r.order_request_id)
                                .Select(r => r.order_request_id)
                                .FirstOrDefault()
                            && p.status == "PAID")
                        .Sum(p => (decimal?)p.amount)
                })
                .FirstOrDefaultAsync(ct);
        }
    }
}
