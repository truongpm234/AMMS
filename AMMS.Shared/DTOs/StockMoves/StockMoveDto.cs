using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Shared.DTOs.StockMoves
{
    public class StockMoveDto
    {
        public int move_id { get; set; }
        public int? material_id { get; set; }
        public string? type { get; set; }
        public decimal? qty { get; set; }
        public string? ref_doc { get; set; }
        public int? user_id { get; set; }
        public DateTime? move_date { get; set; }
        public string? note { get; set; }
        public string note_vn { get; set; } = "";
    }

    /// <summary>
    /// Tổng hợp biến động kho theo 1 vật tư trong khoảng thời gian.
    /// </summary>
    public class StockMoveSummaryDto
    {
        public int? material_id { get; set; }
        public string? material_code { get; set; }
        public string? material_name { get; set; }
        public string? unit { get; set; }

        /// <summary>Tổng nhập kho (type = IN).</summary>
        public decimal total_in { get; set; }

        /// <summary>Tổng xuất kho (type = OUT).</summary>
        public decimal total_out { get; set; }

        /// <summary>Tổng hoàn trả (type = RETURN).</summary>
        public decimal total_return { get; set; }

        /// <summary>Chênh lệch = IN + RETURN - OUT.</summary>
        public decimal net_change { get; set; }

        public int move_count { get; set; }
    }
}

