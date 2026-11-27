namespace AMMS.Shared.DTOs.Requests
{
    /// <summary>
    /// Thông tin cần thiết để khách đặt cọc — bản báo giá đang active.
    /// Dùng cho GET /api/Requests/{request_id}/active-deposit-info.
    /// </summary>
    public class ActiveDepositInfoDto
    {
        public int request_id { get; set; }

        /// <summary>estimate_id của bản is_active = true. 0 nếu không có bản nào active.</summary>
        public int estimate_id { get; set; }

        /// <summary>quote_id đi kèm estimate đang active. null nếu chưa có quote.</summary>
        public int? quote_id { get; set; }

        public decimal deposit_amount { get; set; }
        public decimal final_total_cost { get; set; }

        /// <summary>Hạn thanh toán = verified_at + 7 ngày. null nếu chưa verify.</summary>
        public DateTime? quote_expires_at { get; set; }

        /// <summary>True khi FE được phép tạo link thanh toán ngay.</summary>
        public bool can_deposit { get; set; }

        /// <summary>
        /// Lý do không cọc được: null | "quote_expired" | "not_active_estimate"
        /// | "wrong_status" | "quote_not_initialized" | "request_rejected" | "request_cancelled".
        /// </summary>
        public string? reason { get; set; }

        /// <summary>Message tiếng Anh/tiếng Việt để FE hiển thị trực tiếp.</summary>
        public string? message { get; set; }

        /// <summary>
        /// Số bản báo giá đang is_active = true cho request này.
        /// BE hiện KHÔNG có ràng buộc DB nên có thể > 1 — FE dùng field này để phát hiện bất thường.
        /// </summary>
        public int active_estimate_count { get; set; }

        public string? process_status { get; set; }
    }
}
