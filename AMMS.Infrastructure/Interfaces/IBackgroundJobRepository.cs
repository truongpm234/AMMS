using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Models;

namespace AMMS.Infrastructure.Interfaces
{
    /// <summary>
    /// Repository cho các background job (Hangfire).
    /// Toàn bộ truy vấn LINQ/EF Core của Jobs được gom về đây.
    /// </summary>
    public interface IBackgroundJobRepository
    {
        Task<int> SaveChangesAsync(CancellationToken ct = default);
        Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);

        // ============ AutoStartProductionJob ============
        Task<List<ProductionDueRow>> GetDueScheduledProductionsAsync(DateTime now, CancellationToken ct = default);

        // ============ QuoteExpiryJob ============
        Task<List<ExpiredQuoteRow>> GetExpiredVerifiedRequestsAsync(DateTime now, CancellationToken ct = default);
        Task<order_request?> GetRequestTrackingByIdAsync(int requestId, CancellationToken ct = default);
        Task<List<quote>> GetNonAcceptedQuotesTrackingAsync(int requestId, CancellationToken ct = default);
        Task<List<payment>> GetPendingPayOsPaymentsTrackingAsync(int requestId, CancellationToken ct = default);

        // ============ AutoSendDealAfterVerifiedJob ============
        Task<List<int>> GetVerifiedDealRequestIdsAsync(DateTime now, CancellationToken ct = default);

        // ============ AutoCompleteDeliveredAfter7DaysJob ============
        Task<List<int>> GetDeliveredOrderIdsBeforeAsync(DateTime cutoff, CancellationToken ct = default);
        Task<order?> GetOrderTrackingAsync(int orderId, CancellationToken ct = default);
        Task<order_request?> GetRequestTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<production?> GetLatestProductionTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<production>> GetProductionsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<production?> GetProductionForDeliveryEmailAsync(int orderId, CancellationToken ct = default);
        Task<order?> GetOrderNoTrackingAsync(int orderId, CancellationToken ct = default);
        Task<order_request?> GetRequestNoTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateByRequestAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);

        // ============ AutoCancelPendingRequestAfter3DaysJob ============
        Task<List<int>> GetStalePendingRequestIdsAsync(DateTime cutoff, CancellationToken ct = default);

        // ============ DeliveryHandoverEmailJob ============
        Task<DeliveryHandoverData?> GetDeliveryHandoverDataAsync(int orderId, CancellationToken ct = default);
    }
}
