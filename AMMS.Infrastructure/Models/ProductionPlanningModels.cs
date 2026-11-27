namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Má»™t dÃ²ng production Ä‘Ã£ tá»›i thá»i Ä‘iá»ƒm báº¯t Ä‘áº§u theo lá»‹ch (dÃ¹ng cho job auto start).
    /// </summary>
    public sealed class ProductionDueRow
    {
        public int ProdId { get; set; }
        public int? OrderId { get; set; }
        public string? ProdKind { get; set; }
        public string? ProductionCode { get; set; }
        public DateTime? PlannedStart { get; set; }
        public string? ProductionStatus { get; set; }
        public string? OrderStatus { get; set; }
        public bool? LayoutConfirmed { get; set; }
        public bool? IsProductionReady { get; set; }
    }

    /// <summary>
    /// ThÃ´ng tin Ä‘á»‹nh danh tá»‘i thiá»ƒu cá»§a production (id, order, loáº¡i, tráº¡ng thÃ¡i).
    /// </summary>
    public sealed class ProductionSummaryRow
    {
        public int prod_id { get; set; }
        public int? order_id { get; set; }
        public string? prod_kind { get; set; }
        public string? code { get; set; }
        public string? status { get; set; }
    }

    /// <summary>
    /// Tráº¡ng thÃ¡i/káº¿t thÃºc cá»§a tá»«ng task trong má»™t production.
    /// </summary>
    public sealed class TaskStatusRow
    {
        public string? status { get; set; }
        public DateTime? end_time { get; set; }
    }

    /// <summary>
    /// DÃ²ng product_type_process (id + code) dÃ¹ng khi láº­p lá»‹ch.
    /// </summary>
    public sealed class ProductTypeProcessRow
    {
        public int process_id { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
        public int? seq_num { get; set; }
    }

    /// <summary>
    /// Khoáº£ng thá»i gian mÃ¡y Ä‘ang báº­n (theo task).
    /// </summary>
    public sealed class TaskBusyInterval
    {
        public DateTime? Start { get; set; }
        public DateTime? End { get; set; }
    }

    /// <summary>
    /// ThÃ´ng tin tá»‘i thiá»ƒu cá»§a order_request dÃ¹ng khi láº­p lá»‹ch.
    /// </summary>
    public sealed class OrderRequestSbRow
    {
        public int order_request_id { get; set; }
        public string? product_type { get; set; }
        public int? quantity { get; set; }
        public DateTime? order_request_date { get; set; }
        public int? accepted_estimate_id { get; set; }
        public DateTime? delivery_date { get; set; }
        public int? number_of_plates { get; set; }
        public bool? is_one_side_box { get; set; }
        public int? product_length_mm { get; set; }
        public int? product_width_mm { get; set; }
        public int? product_height_mm { get; set; }
    }

    /// <summary>
    /// ÄuÃ´i hÃ ng Ä‘á»£i (thá»i Ä‘iá»ƒm káº¿t thÃºc dá»± kiáº¿n) cá»§a cÃ¡c order cÅ© hÆ¡n â€” dÃ¹ng cho FIFO khi láº­p lá»‹ch.
    /// </summary>
    public sealed class QueueTailRow
    {
        public DateTime? queue_tail { get; set; }
    }

    /// <summary>
    /// Order thành viên (active) của một GROUP production.
    /// </summary>
    public sealed class GroupMemberOrderRow
    {
        public int order_id { get; set; }
        public string? code { get; set; }
        public bool? is_production_ready { get; set; }
    }

    /// <summary>
    /// á»¨ng viÃªn cho "cÃ´ng Ä‘oáº¡n trÆ°á»›c" khi kiá»ƒm tra phá»¥ thuá»™c giá»¯a cÃ¡c production.
    /// </summary>
    public sealed class PreviousStageTaskRef
    {
        public int? task_id { get; set; }
        public int? prod_id { get; set; }
        public string? prod_kind { get; set; }
        public int? seq_num { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
        public string? status { get; set; }
        public DateTime? start_time { get; set; }
        public DateTime? end_time { get; set; }
        public DateTime? created_at { get; set; }
    }

    /// <summary>
    /// ThÃ´ng tin order + request + order_item Ä‘áº§u tiÃªn dÃ¹ng Ä‘á»ƒ láº­p lá»‹ch sáº£n xuáº¥t.
    /// </summary>
    public sealed class ProductionPlanningRow
    {
        public int order_id { get; set; }
        public DateTime? order_date { get; set; }
        public DateTime? order_delivery_date { get; set; }
        public int? order_request_id { get; set; }
        public int? accepted_estimate_id { get; set; }
        public int? request_qty { get; set; }
        public DateTime? request_delivery_date { get; set; }
        public int? number_of_plates { get; set; }
        public bool? is_one_side_box { get; set; }
        public int? product_length_mm { get; set; }
        public int? product_width_mm { get; set; }
        public int? product_height_mm { get; set; }

        public string? first_item_process { get; set; }
        public int? first_item_qty { get; set; }
        public int? first_item_length { get; set; }
        public int? first_item_width { get; set; }
        public int? first_item_height { get; set; }
    }

    /// <summary>
    /// PhÆ°Æ¡ng thá»©c sáº£n xuáº¥t cá»§a production má»›i nháº¥t theo order.
    /// </summary>
    public sealed class ProductionPlanningInfo
    {
        public string? prod_method { get; set; }
        public int? sub_product_id { get; set; }
        public int sub_product_used_qty { get; set; }
        public int nvl_qty { get; set; }
    }

    /// <summary>
    /// CÃ¡c chá»‰ sá»‘ cá»§a cost_estimate cáº§n cho viá»‡c láº­p lá»‹ch (khÃ´ng kÃ©o toÃ n bá»™ entity).
    /// </summary>
    public sealed class est_plan
    {
        public int EstimateId { get; set; }
        public decimal? SheetsTotal { get; set; }
        public decimal? SheetsRequired { get; set; }
        public int? NUp { get; set; }
        public decimal? TotalAreaM2 { get; set; }
    }
}
