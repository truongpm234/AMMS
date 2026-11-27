using AMMS.Infrastructure.Entities;
using AMMS.Shared.DTOs.Email;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Infrastructure.Interfaces
{
    public interface IQuoteRepository
    {
        Task AddAsync(quote entity);
        Task<quote?> GetByIdAsync(int id);
        Task SaveChangesAsync();
        Task<QuoteEmailComparePreviewResponse> BuildPreviewAsync(int requestId, CancellationToken ct = default);

        // ---- quote helpers (DealService) ----
        Task<quote?> GetByIdForRequestAndEstimateAsync(int quoteId, int orderRequestId, int estimateId, CancellationToken ct = default);
        Task<quote?> GetLatestForRequestAndEstimateAsync(int orderRequestId, int estimateId, CancellationToken ct = default);
        Task<bool> SaveChangesAsync(CancellationToken ct = default);
    }
}

