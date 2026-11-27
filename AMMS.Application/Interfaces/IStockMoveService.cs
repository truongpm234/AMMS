using AMMS.Shared.DTOs.Common;
using AMMS.Shared.DTOs.StockMoves;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Application.Interfaces
{
    public interface IStockMoveService
    {
        Task<PagedResultLite<StockMoveDto>> GetPagedAsync(
            int page,
            int pageSize,
            int? materialId = null,
            string? type = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? userId = null,
            string? keyword = null,
            CancellationToken ct = default);

        /// <summary>Tổng hợp tồn kho theo vật tư (nhập - xuất) trong khoảng ngày.</summary>
        Task<List<StockMoveSummaryDto>> GetSummaryAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default);
    }
}

