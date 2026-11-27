using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.Constants;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories
{
    public class PaymentRepository : IPaymentRepository
    {
        private readonly AppDbContext _db;
        public PaymentRepository(AppDbContext db) => _db = db;

        public Task AddAsync(payment entity, CancellationToken ct = default)
            => _db.payments.AddAsync(entity, ct).AsTask();

        /// <summary>
        /// Tra cứu thanh toán có lọc, sắp xếp mới nhất trước.
        /// Dùng cho màn hình đối soát của kế toán / manager.
        /// </summary>
        public async Task<(List<payment> Items, int Total)> QueryPagedAsync(
            int page,
            int pageSize,
            string? status = null,
            string? provider = null,
            string? paymentType = null,
            int? orderRequestId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            CancellationToken ct = default)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 200) pageSize = 200;

            var q = _db.payments.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                var s = status.Trim().ToUpperInvariant();
                q = q.Where(x => x.status != null && x.status.ToUpper() == s);
            }

            if (!string.IsNullOrWhiteSpace(provider))
            {
                var p = provider.Trim().ToUpperInvariant();
                q = q.Where(x => x.provider != null && x.provider.ToUpper() == p);
            }

            if (!string.IsNullOrWhiteSpace(paymentType))
            {
                var t = paymentType.Trim().ToUpperInvariant();
                q = q.Where(x => x.payment_type != null && x.payment_type.ToUpper() == t);
            }

            if (orderRequestId.HasValue)
                q = q.Where(x => x.order_request_id == orderRequestId.Value);

            if (fromDate.HasValue)
                q = q.Where(x => x.created_at >= fromDate.Value);

            if (toDate.HasValue)
                q = q.Where(x => x.created_at <= toDate.Value);

            var total = await q.CountAsync(ct);

            var items = await q
                .OrderByDescending(x => x.payment_id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            return (items, total);
        }

        public async Task GetByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
            => await _db.payments.AsNoTracking()
                .FirstOrDefaultAsync(x => x.order_request_id == orderRequestId, ct);

        public Task<payment?> GetPaidByProviderOrderCodeAsync(string provider, long orderCode, CancellationToken ct = default)
            => _db.payments.AsNoTracking()
                .FirstOrDefaultAsync(x => x.provider == provider && x.order_code == orderCode && x.status == "PAID", ct);

        public Task<bool> IsPaidAsync(int orderRequestId, CancellationToken ct = default)
            => _db.payments.AsNoTracking()
                .AnyAsync(x => x.order_request_id == orderRequestId && x.status == "PAID", ct);

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
            => _db.SaveChangesAsync(ct);

        public Task<payment?> GetLatestByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .Where(p => p.order_request_id == orderRequestId && p.provider == "PAYOS")
                .OrderByDescending(p => p.paid_at ?? DateTime.MinValue)
                .ThenByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<payment?> GetLatestPendingByRequestIdAsync(int requestId, CancellationToken ct)
        {
            return await _db.payments
                .AsNoTracking()
                .Where(x =>
                    x.provider == "PAYOS" &&
                    x.order_request_id == requestId &&
                    x.payment_type == PaymentTypes.Deposit &&
                    x.status == "PENDING")
                .OrderByDescending(x => x.created_at)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<payment?> GetLatestPendingByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default)
        {
            return await _db.payments
                .AsNoTracking()
                .Where(x =>
                    x.provider == "PAYOS" &&
                    x.order_request_id == requestId &&
                    x.payment_type == paymentType &&
                    x.status == "PENDING")
                .OrderByDescending(x => x.created_at)
                .ThenByDescending(x => x.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<payment?> GetLatestByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default)
        {
            return await _db.payments
                .AsNoTracking()
                .Where(x =>
                    x.provider == "PAYOS" &&
                    x.order_request_id == requestId &&
                    x.payment_type == paymentType)
                .OrderByDescending(x => x.paid_at ?? x.created_at)
                .ThenByDescending(x => x.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task UpsertPendingAsync(payment p, CancellationToken ct)
        {
            var existing = await _db.payments
                .FirstOrDefaultAsync(x => x.provider == p.provider && x.order_code == p.order_code, ct);

            if (existing == null)
            {
                await _db.payments.AddAsync(p, ct);
            }
            else
            {
                existing.status = "PENDING";
                existing.amount = p.amount;
                existing.payment_type = p.payment_type;
                existing.payos_payment_link_id = p.payos_payment_link_id;
                existing.payos_transaction_id = p.payos_transaction_id;
                existing.payos_raw = p.payos_raw;
                existing.updated_at = p.updated_at;

                if ((existing.estimate_id == null || existing.estimate_id <= 0) && p.estimate_id > 0)
                    existing.estimate_id = p.estimate_id;

                if ((existing.quote_id == null || existing.quote_id <= 0) && p.quote_id > 0)
                    existing.quote_id = p.quote_id;
            }
        }

        public async Task<payment?> GetLatestPendingByRequestIdAndEstimateIdAsync(int requestId, int estimateId, CancellationToken ct = default)
        {
            return await _db.payments
                .AsNoTracking()
                .Where(p =>
                    p.order_request_id == requestId &&
                    p.estimate_id == estimateId &&
                    p.provider == "PAYOS" &&
                    p.payment_type == PaymentTypes.Deposit &&
                    p.status == "PENDING")
                .OrderByDescending(p => p.created_at)
                .ThenByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<payment?> GetByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments.AsNoTracking()
                .Where(p => p.provider == "PAYOS" && p.order_code == orderCode)
                .OrderByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<payment?> GetLatestByRequestIdAndEstimateIdAsync(
            int requestId,
            int estimateId,
            CancellationToken ct = default)
        {
            return await _db.payments
                .AsNoTracking()
                .Where(p =>
                    p.provider == "PAYOS" &&
                    p.order_request_id == requestId &&
                    p.estimate_id == estimateId &&
                    p.payment_type == PaymentTypes.Deposit)
                .OrderByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        /// <summary>
        /// Chạy một khối nghiệp vụ trong transaction có execution strategy (retry-safe).
        /// Callback trả về (result, rollback); rollback = true sẽ rollback transaction.
        /// </summary>
        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<(T result, bool rollback)>> action,
            CancellationToken ct = default)
        {
            var strategy = _db.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);

                var (result, rollback) = await action(ct);

                if (rollback)
                    await tx.RollbackAsync(ct);
                else
                    await tx.CommitAsync(ct);

                return result;
            });
        }

        // ===================== snapshot queries =====================

        public Task<order_request?> GetRequestForPaymentAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == orderRequestId, ct);
        }

        public Task<order_request?> GetRequestByOrderIdForPaymentAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<payment?> GetPayOsPaymentByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments
                .FirstOrDefaultAsync(p => p.provider == "PAYOS" && p.order_code == orderCode, ct);
        }

        public Task<payment?> GetLatestPayOsPaymentByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .Where(p => p.provider == "PAYOS" && p.order_code == orderCode)
                .OrderByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<payment?> GetLatestPayOsPaymentForUpdateAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments
                .Where(p => p.provider == "PAYOS" && p.order_code == orderCode)
                .OrderByDescending(p => p.payment_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<payment>> GetPaidPaymentsByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .Where(p => p.order_request_id == orderRequestId && p.status == "PAID")
                .OrderBy(p => p.payment_id)
                .ToListAsync(ct);
        }

        public Task<order?> GetOrderForPaymentAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<cost_estimate?> GetEstimateForPaymentAsync(int estimateId, int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.estimate_id == estimateId &&
                    x.order_request_id == orderRequestId,
                    ct);
        }

        public Task<payment?> GetPayOsPaymentTrackedByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments
                .FirstOrDefaultAsync(p => p.provider == "PAYOS" && p.order_code == orderCode, ct);
        }

        public Task<int?> GetLatestEstimateIdForRequestAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId)
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .Select(x => (int?)x.estimate_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<List<payment>> GetPaidOrSuccessPaymentsByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .Where(x =>
                    x.order_request_id == orderRequestId &&
                    x.provider == "PAYOS" &&
                    (x.status == "PAID" || x.status == "SUCCESS"))
                .ToListAsync(ct);
        }

        public Task<order_request?> GetRequestWithTrackingByOrderIdForPaymentAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<cost_estimate?> GetEstimateWithTrackingForPaymentAsync(int estimateId, int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .FirstOrDefaultAsync(x =>
                    x.estimate_id == estimateId &&
                    x.order_request_id == orderRequestId,
                    ct);
        }

        public Task<cost_estimate?> GetLatestEstimateForPaymentAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId)
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .FirstOrDefaultAsync(ct);
        }

        /// <summary>
        /// Đếm số bản cost_estimate đang active, dùng để phát hiện dữ liệu bất thường
        /// (nhiều hơn 1 bản active/request) trước khi FE chọn bản để cọc.
        /// </summary>
        public Task<int> CountActiveEstimatesAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .CountAsync(x => x.order_request_id == orderRequestId && x.is_active, ct);
        }

        public Task<quote?> GetQuoteWithTrackingForPaymentAsync(int quoteId, CancellationToken ct = default)
        {
            return _db.quotes
                .FirstOrDefaultAsync(x => x.quote_id == quoteId, ct);
        }

        public Task<int?> GetQuoteIdByRequestAndEstimateAsync(int orderRequestId, int estimateId, CancellationToken ct = default)
        {
            return _db.quotes
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId && x.estimate_id == estimateId)
                .OrderByDescending(x => x.quote_id)
                .Select(x => (int?)x.quote_id)
                .FirstOrDefaultAsync(ct);
        }

        public async Task ResetOtherEstimatesActiveAsync(int orderRequestId, int keepEstimateId, CancellationToken ct = default)
        {
            await _db.cost_estimates
                .Where(x => x.order_request_id == orderRequestId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.is_active, x => x.estimate_id == keepEstimateId), ct);
        }

        public async Task UpdateQuoteStatusesForRequestAsync(int orderRequestId, int acceptedQuoteId, CancellationToken ct = default)
        {
            await _db.quotes
                .Where(x => x.order_request_id == orderRequestId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.status,
                        x => x.quote_id == acceptedQuoteId ? "Accepted" : "Rejected"), ct);
        }

        public Task<production?> GetLatestProductionForPaymentAsync(int orderId, CancellationToken ct = default)
        {
            return _db.productions
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderByDescending(x => x.prod_id)
                .FirstOrDefaultAsync(ct);
        }

        public Task<bool> PaymentExistsByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return _db.payments
                .AsNoTracking()
                .AnyAsync(x => x.order_code == orderCode, ct);
        }

        public Task<order_request?> GetRequestWithTrackingForPaymentAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == orderRequestId, ct);
        }

        public Task<cost_estimate?> GetEstimateByIdForPaymentAsync(int estimateId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.estimate_id == estimateId, ct);
        }
    }
}
