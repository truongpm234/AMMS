using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Interfaces
{
    public interface IPaymentRepository
    {
        Task AddAsync(payment entity, CancellationToken ct = default);

        /// <summary>
        /// Tra cứu thanh toán có lọc (phục vụ đối soát của kế toán / manager).
        /// </summary>
        Task<(List<payment> Items, int Total)> QueryPagedAsync(
            int page,
            int pageSize,
            string? status = null,
            string? provider = null,
            string? paymentType = null,
            int? orderRequestId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            CancellationToken ct = default);


        Task GetByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<payment?> GetPaidByProviderOrderCodeAsync(string provider, long orderCode, CancellationToken ct = default);
        Task<int> SaveChangesAsync(CancellationToken ct = default);
        Task<bool> IsPaidAsync(int orderRequestId, CancellationToken ct = default);
        Task<payment?> GetLatestByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<payment?> GetLatestPendingByRequestIdAsync(int requestId, CancellationToken ct);
        Task UpsertPendingAsync(payment p, CancellationToken ct);
        Task<payment?> GetLatestPendingByRequestIdAndEstimateIdAsync(int requestId, int estimateId, CancellationToken ct = default);
        Task<payment?> GetByOrderCodeAsync(long orderCode, CancellationToken ct = default);
        Task<payment?> GetLatestByRequestIdAndEstimateIdAsync(int requestId, int estimateId, CancellationToken ct = default);
        Task<payment?> GetLatestPendingByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default);
        Task<payment?> GetLatestByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default);

        // ---- transaction helpers (dùng cho luồng xác nhận thanh toán) ----
        Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<(T result, bool rollback)>> action, CancellationToken ct = default);

        // ---- snapshot queries (chỉ đọc, dùng trong luồng xác nhận thanh toán) ----
        Task<order_request?> GetRequestForPaymentAsync(int orderRequestId, CancellationToken ct = default);
        Task<order_request?> GetRequestByOrderIdForPaymentAsync(int orderId, CancellationToken ct = default);
        Task<payment?> GetPayOsPaymentByOrderCodeAsync(long orderCode, CancellationToken ct = default);
        Task<payment?> GetLatestPayOsPaymentByOrderCodeAsync(long orderCode, CancellationToken ct = default);
        Task<payment?> GetLatestPayOsPaymentForUpdateAsync(long orderCode, CancellationToken ct = default);
        Task<List<payment>> GetPaidPaymentsByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<order?> GetOrderForPaymentAsync(int orderId, CancellationToken ct = default);
        Task<cost_estimate?> GetEstimateForPaymentAsync(int estimateId, int orderRequestId, CancellationToken ct = default);
        Task<cost_estimate?> GetEstimateWithTrackingForPaymentAsync(int estimateId, int orderRequestId, CancellationToken ct = default);
        Task<cost_estimate?> GetLatestEstimateForPaymentAsync(int orderRequestId, CancellationToken ct = default);

        /// <summary>
        /// Đếm số bản cost_estimate đang is_active = true cho 1 request.
        /// DB không có ràng buộc chỉ 1 bản active nên cần đếm để cảnh báo FE.
        /// </summary>
        Task<int> CountActiveEstimatesAsync(int orderRequestId, CancellationToken ct = default);

        Task<quote?> GetQuoteWithTrackingForPaymentAsync(int quoteId, CancellationToken ct = default);
        Task<int?> GetQuoteIdByRequestAndEstimateAsync(int orderRequestId, int estimateId, CancellationToken ct = default);
        Task<production?> GetLatestProductionForPaymentAsync(int orderId, CancellationToken ct = default);
        Task ResetOtherEstimatesActiveAsync(int orderRequestId, int keepEstimateId, CancellationToken ct = default);
        Task UpdateQuoteStatusesForRequestAsync(int orderRequestId, int acceptedQuoteId, CancellationToken ct = default);

        // ---- write helpers (DealService) ----
        Task<bool> PaymentExistsByOrderCodeAsync(long orderCode, CancellationToken ct = default);
        Task<order_request?> GetRequestWithTrackingForPaymentAsync(int orderRequestId, CancellationToken ct = default);
        Task<order_request?> GetRequestWithTrackingByOrderIdForPaymentAsync(int orderId, CancellationToken ct = default);
        Task<cost_estimate?> GetEstimateByIdForPaymentAsync(int estimateId, CancellationToken ct = default);
        Task<payment?> GetPayOsPaymentTrackedByOrderCodeAsync(long orderCode, CancellationToken ct = default);
        Task<int?> GetLatestEstimateIdForRequestAsync(int orderRequestId, CancellationToken ct = default);
        Task<List<payment>> GetPaidOrSuccessPaymentsByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
    }
}
