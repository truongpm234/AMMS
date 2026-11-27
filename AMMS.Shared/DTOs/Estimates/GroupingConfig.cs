namespace AMMS.Shared.DTOs.Estimates
{
    /// <summary>
    /// Cấu hình cho thuật toán ghép nhóm sản xuất (greedy batch formation).
    /// Lưu trong bảng AMMS_DB.estimate_config với config_group = "grouping".
    ///
    /// Ý nghĩa nghiệp vụ:
    /// - setup_minutes_*     : thời gian setup cố định mỗi lần chạy máy cho 1 công đoạn.
    /// - changeover_minutes_*: thời gian đổi vật tư khi 2 đơn dùng vật tư khác nhau.
    /// - max_orders_per_group_batch: chặn trên số đơn trong 1 batch ghép nhóm.
    /// </summary>
    public class GroupingConfig
    {
        // ----- Setup (phút) -----
        public decimal setup_minutes_phu { get; set; } = 25;
        public decimal setup_minutes_can { get; set; } = 30;
        public decimal setup_minutes_boi { get; set; } = 20;
        public decimal setup_minutes_default { get; set; } = 15;

        // ----- Changeover (phút) -----
        public decimal changeover_minutes_phu { get; set; } = 35;
        public decimal changeover_minutes_can { get; set; } = 40;
        public decimal changeover_minutes_boi { get; set; } = 30;
        public decimal changeover_minutes_default { get; set; } = 25;

        /// <summary>
        /// Số đơn tối đa trong 1 batch ghép nhóm.
        /// Tính từ dữ liệu thực tế: CAN là bottleneck (capacity 2.350/h) => 1 đơn ~46 phút chạy.
        /// Với giờ hành chính 8h/ca: 30 + (40+46) x 5 = 460 phút => 5 đơn vừa 1 ca.
        /// </summary>
        public int max_orders_per_group_batch { get; set; } = 5;

        /// <summary>
        /// Tra cứu setup minutes theo công đoạn, fallback về default.
        /// </summary>
        public int GetSetupMinutes(string? processCode) => (processCode ?? "").Trim().ToUpperInvariant() switch
        {
            "PHU" => (int)setup_minutes_phu,
            "CAN" or "CAN_MANG" => (int)setup_minutes_can,
            "BOI" => (int)setup_minutes_boi,
            _ => (int)setup_minutes_default
        };

        /// <summary>
        /// Tra cứu changeover minutes theo công đoạn, fallback về default.
        /// </summary>
        public int GetChangeoverMinutes(string? processCode) => (processCode ?? "").Trim().ToUpperInvariant() switch
        {
            "PHU" => (int)changeover_minutes_phu,
            "CAN" or "CAN_MANG" => (int)changeover_minutes_can,
            "BOI" => (int)changeover_minutes_boi,
            _ => (int)changeover_minutes_default
        };

        /// <summary>Chặn trên an toàn nếu config bị nhập sai.</summary>
        public int GetSafeMaxOrdersPerBatch()
        {
            if (max_orders_per_group_batch < 2) return 2;
            if (max_orders_per_group_batch > 50) return 50;
            return max_orders_per_group_batch;
        }
    }
}
