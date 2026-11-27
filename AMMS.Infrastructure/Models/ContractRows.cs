namespace AMMS.Infrastructure.Models
{
    /// <summary>Thong tin toi thieu cua order de xu ly hop dong.</summary>
    public sealed class OrderContractBaseRow
    {
        public int order_id { get; set; }
        public string? code { get; set; }
        public int? quote_id { get; set; }
    }

    /// <summary>Thong tin toi thieu cua order_request de xu ly hop dong.</summary>
    public sealed class RequestContractRow
    {
        public int order_request_id { get; set; }
        public int? quote_id { get; set; }
        public int? accepted_estimate_id { get; set; }
    }

    /// <summary>Thong tin toi thieu cua cost_estimate de xu ly hop dong.</summary>
    public sealed class ContractEstimateRow
    {
        public int estimate_id { get; set; }
        public int order_request_id { get; set; }
        public bool is_active { get; set; }
        public DateTime? created_at { get; set; }
        public string? consultant_contract_path { get; set; }
        public string? customer_signed_contract_path { get; set; }
    }
}
