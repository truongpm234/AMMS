namespace AMMS.Infrastructure.Models
{
    /// <summary>Request da het han bao gia (QuoteExpiryJob).</summary>
    public sealed class ExpiredQuoteRow
    {
        public int RequestId { get; set; }
        public DateTime VerifiedAt { get; set; }
        public DateTime ExpiredAt { get; set; }
    }

    /// <summary>Du lieu ban giao don hang (DeliveryHandoverEmailJob).</summary>
    public sealed class DeliveryHandoverData
    {
        public int OrderId { get; set; }
        public string? OrderCode { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerEmail { get; set; }
        public string? CustomerPhone { get; set; }
        public string? ConsultantEmail { get; set; }
        public decimal? TotalAmount { get; set; }
        public decimal? PaidAmount { get; set; }
        public string? DeliveryNote { get; set; }
        public string? ProductName { get; set; }
        public int? Quantity { get; set; }
    }
}
