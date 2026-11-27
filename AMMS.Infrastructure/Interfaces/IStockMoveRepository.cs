using AMMS.Infrastructure.Entities;
using AMMS.Shared.DTOs.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Infrastructure.Interfaces
{
    public interface IStockMoveRepository
    {
        Task<PagedResultLite<stock_move>> GetPagedAsync(
            int page,
            int pageSize,
            int? materialId = null,
            string? type = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? userId = null,
            string? keyword = null,
            CancellationToken ct = default);

        /// <summary>Tổng hợp theo vật tư: IN / OUT / RETURN trong khoảng ngày.</summary>
        Task<List<StockMoveAggregateRow>> GetSummaryAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default);
    }

    /// <summary>Dòng tổng hợp biến động kho (projection từ SQL).</summary>
    public class StockMoveAggregateRow
    {
        public int? material_id { get; set; }
        public string? material_code { get; set; }
        public string? material_name { get; set; }
        public string? unit { get; set; }
        public decimal total_in { get; set; }
        public decimal total_out { get; set; }
        public decimal total_return { get; set; }
        public int move_count { get; set; }
    }
}
