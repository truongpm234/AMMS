using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn LINQ/EF Core cho order, order_request, quote (dùng trong luồng sản xuất).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<order?> GetOrderForUpdateAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<order?> GetOrderWithTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.orders
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<List<order>> GetOrdersByIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default)
        {
            var ids = orderIds?.Distinct().ToList() ?? new List<int>();

            return _db.orders
                .AsNoTracking()
                .Where(x => ids.Contains(x.order_id))
                .ToListAsync(ct);
        }

        public Task<List<order>> GetOrdersForAutoStartAsync(DateTime now, CancellationToken ct = default)
        {
            return _db.orders
                .AsNoTracking()
                .Where(x =>
                    x.status != "InProcessing" &&
                    x.status != "Importing" &&
                    x.status != "Delivery" &&
                    x.status != "Completed" &&
                    x.status != "Finished" &&
                    x.status != "Cancelled")
                .ToListAsync(ct);
        }

        public Task<order_request?> GetRequestWithTrackingAsync(int requestId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_request_id == requestId, ct);
        }

        public Task<order_request?> GetRequestWithTrackingByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_requests
                .FirstOrDefaultAsync(x => x.order_id == orderId, ct);
        }

        public Task<quote?> GetQuoteWithTrackingByIdAsync(int quoteId, CancellationToken ct = default)
        {
            return _db.quotes
                .FirstOrDefaultAsync(x => x.quote_id == quoteId, ct);
        }

        public Task<int?> GetQuoteIdByRequestAndEstimateAsync(int requestId, int estimateId, CancellationToken ct = default)
        {
            return _db.quotes
                .AsNoTracking()
                .Where(x => x.order_request_id == requestId && x.estimate_id == estimateId)
                .OrderByDescending(x => x.quote_id)
                .Select(x => (int?)x.quote_id)
                .FirstOrDefaultAsync(ct);
        }
    }
}
