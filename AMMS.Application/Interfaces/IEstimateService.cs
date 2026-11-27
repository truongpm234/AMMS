using AMMS.Infrastructure.Entities;
using AMMS.Shared.DTOs.Email;
using AMMS.Shared.DTOs.Estimates;
using AMMS.Shared.DTOs.Requests;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Application.Interfaces
{
    public interface IEstimateService
    {
        Task UpdateFinalCostAsync(int orderRequestId, decimal? finalCostInput);
        Task<cost_estimate?> GetEstimateByIdAsync(int estimateId);
        Task<DepositByRequestResponse?> GetDepositByRequestIdAsync(int requestId, CancellationToken ct = default);
        Task<bool> OrderRequestExistsAsync(int order_request_id);
        Task<int> SaveFeCostEstimateAsync(CostEstimateInsertRequest req, CancellationToken ct = default);
        Task<List<RequestEstimateDto>> GetAllEstimatesFlatByRequestIdAsync(int requestId, CancellationToken ct = default);
        Task<QuoteEmailComparePreviewResponse> BuildPreviewAsync(int requestId, CancellationToken ct = default);
        Task<string> UploadConsultantContractAsync(int requestId, int estimateId, Stream fileStream, string fileName, string contentType, CancellationToken ct = default);
        Task<UploadCustomerSignedContractResponse> UploadCustomerSignedContractAsync(int requestId, int estimateId, Stream fileStream, string fileName, string contentType, CancellationToken ct = default);
        Task<cost_estimate?> GetTrackingByIdAsync(int estimateId, CancellationToken ct = default);
        Task<RemainingByRequestResponse?> GetRemainingByRequestIdAsync(int requestId, CancellationToken ct = default);
        Task UpdateAlternativeMaterialsAsync(int requestId, int? estimateId, string? paperAlternative, string? waveAlternative, string? alternativeMaterialReason, CancellationToken ct = default);
        Task<GenerateConsultantContractResponse> GenerateConsultantContractAsync(int requestId, int estimateId, CancellationToken ct = default);
        Task SaveConsultantContractPathAsync(int requestId, int estimateId, string consultantContractPath, CancellationToken ct = default);
    }
}
