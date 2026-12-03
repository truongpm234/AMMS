namespace AMMS.Shared.DTOs.Dashboard
{
    /// <summary>
    /// Snapshot tổng thể hệ thống cho dashboard quản trị.
    /// Mọi số liệu đều tính theo giờ VN (AppTime) để khớp dữ liệu trong DB.
    /// </summary>
    public class DashboardOverviewDto
    {
        /// <summary>Thời điểm chụp snapshot (giờ VN).</summary>
        public DateTime generated_at { get; set; }

        /// <summary>Khoảng thời gian đang xem (mặc định 30 ngày gần nhất).</summary>
        public DateTime range_from { get; set; }
        public DateTime range_to { get; set; }

        public DashboardKpiDto kpi { get; set; } = new();

        /// <summary>Sản lượng theo từng ngày trong khoảng đang xem.</summary>
        public List<DashboardTrendPointDto> order_trend { get; set; } = new();

        /// <summary>Phân bố đơn hàng theo trạng thái.</summary>
        public List<DashboardBreakdownItemDto> order_status_breakdown { get; set; } = new();

        /// <summary>Phân bố công đoạn sản xuất theo trạng thái.</summary>
        public List<DashboardBreakdownItemDto> task_status_breakdown { get; set; } = new();

        /// <summary>Tải của từng máy: đang chạy / đã đặt lịch / còn trống.</summary>
        public List<DashboardMachineLoadDto> machine_load { get; set; } = new();

        /// <summary>Vật tư dưới định mức tồn kho tối thiểu.</summary>
        public List<DashboardLowStockItemDto> low_stock_materials { get; set; } = new();

        /// <summary>Đơn hàng sắp tới hạn giao, sắp xếp theo ngày giao tăng dần.</summary>
        public List<DashboardUpcomingOrderDto> upcoming_deliveries { get; set; } = new();

        /// <summary>Công đoạn đang chạy quá thời gian kế hoạch.</summary>
        public List<DashboardOverdueTaskDto> overdue_tasks { get; set; } = new();

        /// <summary>Cảnh báo vận hành cần người quản lý xử lý.</summary>
        public List<DashboardAlertDto> alerts { get; set; } = new();
    }
}