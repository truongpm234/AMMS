namespace AMMS.Shared.DTOs.PayOS
{
    /// <summary>
    /// Response của GET /api/Orders/payos/remaining-status-by-order-id.
    /// Mọi nhánh đều cùng shape; field không áp dụng cho nhánh hiện tại sẽ là null.
    /// </summary>
    public class RemainingPayOsStatusResponse
    {
        /// <summary>false khi không tìm thấy payment remaining. null ở nhánh "đã ghi DB".</summary>
        public bool? found { get; set; }

        public bool paid { get; set; }

        /// <summary>null ở nhánh "đã ghi DB".</summary>
        public bool? processed { get; set; }

        /// <summary>"PAID" | "PENDING" | "CANCELLED" | "EXPIRED" | ...</summary>
        public string? status { get; set; }

        public long? order_code { get; set; }

        /// <summary>Chỉ có khi chưa thanh toán.</summary>
        public string? checkout_url { get; set; }

        /// <summary>Chỉ có khi chưa thanh toán.</summary>
        public string? qr_code { get; set; }

        public bool should_call_return { get; set; }
        public bool should_redirect_frontend { get; set; }

        /// <summary>Có khi should_call_return = true — FE gọi đúng MỘT lần.</summary>
        public string? return_api_url { get; set; }

        /// <summary>Có khi should_redirect_frontend = true.</summary>
        public string? redirect_url { get; set; }

        public string message { get; set; } = "";
    }
}
