namespace AMMS.Shared.DTOs.Dashboard
{
    /// <summary>Các chỉ số chính hiển thị trên thẻ KPI.</summary>
    public class DashboardKpiDto
    {
        // ----- Đơn hàng -----
        public int total_orders { get; set; }
        public int orders_in_range { get; set; }
        public int orders_in_progress { get; set; }
        public int orders_completed { get; set; }
        public int orders_overdue { get; set; }
        public decimal total_order_value { get; set; }

        // ----- Yêu cầu / báo giá -----
        public int pending_requests { get; set; }
        public int waiting_quotes { get; set; }

        // ----- Sản xuất -----
        public int active_productions { get; set; }
        public int tasks_running { get; set; }
        public int tasks_pending { get; set; }
        public int tasks_finished { get; set; }
        public int tasks_overdue { get; set; }

        // ----- Tài chính -----
        public decimal revenue_paid { get; set; }
        public decimal revenue_pending { get; set; }
        public int payments_paid_count { get; set; }
        public int payments_pending_count { get; set; }

        // ----- Kho -----
        public int materials_total { get; set; }
        public int materials_low_stock { get; set; }
        public int materials_out_of_stock { get; set; }

        // ----- Máy -----
        public int machines_total { get; set; }
        public int machines_active { get; set; }
        public int machines_busy_now { get; set; }

        // ----- Nhân sự -----
        public int users_total { get; set; }
        public int users_active { get; set; }
    }

    /// <summary>Một điểm trên biểu đồ xu hướng.</summary>
    public class DashboardTrendPointDto
    {
        public DateTime date { get; set; }
        public int orders_created { get; set; }
        public int orders_completed { get; set; }
        public decimal order_value { get; set; }
    }

    /// <summary>Một dòng trong biểu đồ phân bố (trạng thái → số lượng).</summary>
    public class DashboardBreakdownItemDto
    {
        public string key { get; set; } = "";
        public int count { get; set; }
        public decimal percent { get; set; }
    }
}