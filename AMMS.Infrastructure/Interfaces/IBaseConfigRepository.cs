using AMMS.Shared.DTOs.Estimates;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Infrastructure.Interfaces
{
    public interface IBaseConfigRepository
    {
        Task<EstimateBaseConfigDto> GetAsync(CancellationToken ct);
        Task<PaymentTermsConfig> GetPaymentTermsAsync(CancellationToken ct);

        /// <summary>Đọc cấu hình ghép nhóm (config_group = "grouping").</summary>
        Task<GroupingConfig> GetGroupingAsync(CancellationToken ct);

        Task UpdateAsync(UpdateEstimateBaseConfigRequest dto, CancellationToken ct);
    }
}
