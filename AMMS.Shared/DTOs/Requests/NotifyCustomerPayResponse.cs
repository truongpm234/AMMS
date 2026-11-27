namespace AMMS.Shared.DTOs.Requests
{
    /// <summary>
    /// Response của GET /api/Requests/notify-customer-pay.
    /// Mọi nhánh (kể cả 404) đều trả JSON cùng shape để FE parse thống nhất.
    /// </summary>
    public class NotifyCustomerPayResponse
    {
        /// <summary>"Deposited" | "Full paid" | "Unpaid"</summary>
        public string action { get; set; } = "Unpaid";

        /// <summary>step nội bộ: "deposit_paid" | "full_paid" | "not_paid"</summary>
        public string status { get; set; } = "not_paid";

        public int request_id { get; set; }
        public string? process_status { get; set; }
        public string message { get; set; } = "";
    }
}
