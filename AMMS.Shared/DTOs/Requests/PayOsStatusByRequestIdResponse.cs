namespace AMMS.Shared.DTOs.Requests
{
    /// <summary>
    /// Response của GET /api/Requests/payos/status-by-request-id.
    /// </summary>
    public class PayOsStatusByRequestIdResponse
    {
        public bool paid { get; set; }
        public bool processed { get; set; }

        /// <summary>"PAID" | "PENDING" | "NOT_FOUND" | "CANCELLED" | "EXPIRED" | ...</summary>
        public string status { get; set; } = "PENDING";

        public long order_code { get; set; }
        public int estimate_id { get; set; }
        public int? quote_id { get; set; }
    }
}
