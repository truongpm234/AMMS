namespace AMMS.Shared.DTOs.Dashboard
{
    /// <summary>Tải của một máy tại thời điểm hiện tại.</summary>
    public class DashboardMachineLoadDto
    {
        public int machine_id { get; set; }
        public string machine_code { get; set; } = "";
        public string? process_code { get; set; }
        public int capacity { get; set; }
        public int busy_now { get; set; }
        public int free_now { get; set; }
        public decimal utilization_percent { get; set; }
    }

    /// <summary>Vật tư dưới định mức tồn kho.</summary>
    public class DashboardLowStockItemDto
    {
        public int material_id { get; set; }
        public string code { get; set; } = "";
        public string name { get; set; } = "";
        public string unit { get; set; } = "";
        public decimal stock_qty { get; set; }
        public decimal min_stock { get; set; }
        public decimal shortage { get; set; }
        public bool is_out_of_stock { get; set; }
    }

    /// <summary>Đơn hàng sắp tới hạn giao.</summary>
    public class DashboardUpcomingOrderDto
    {
        public int order_id { get; set; }
        public string code { get; set; } = "";
        public string? status { get; set; }
        public string? payment_status { get; set; }
        public DateTime? delivery_date { get; set; }
        public int days_until_delivery { get; set; }
        public decimal? total_amount { get; set; }
        public bool is_overdue { get; set; }
    }

    /// <summary>Công đoạn đang chạy quá thời gian kế hoạch.</summary>
    public class DashboardOverdueTaskDto
    {
        public int task_id { get; set; }
        public string name { get; set; } = "";
        public string? status { get; set; }
        public string? machine { get; set; }
        public int? prod_id { get; set; }
        public string? prod_code { get; set; }
        public DateTime? planned_end_time { get; set; }
        public int overdue_hours { get; set; }
    }

    /// <summary>Cảnh báo vận hành.</summary>
    public class DashboardAlertDto
    {
        /// <summary>info | warning | critical</summary>
        public string level { get; set; } = "info";

        /// <summary>Mã cảnh báo để FE map icon / hành động.</summary>
        public string code { get; set; } = "";

        public string message { get; set; } = "";
        public int count { get; set; }
    }
}