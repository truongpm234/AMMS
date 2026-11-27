using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Models
{
    /// <summary>Production kÃ¨m cÃ¡c field thÆ°á»ng dÃ¹ng khi dá»±ng DTO thá»±c thi.</summary>
    public class ProductionFullRow
    {
        public int prod_id { get; set; }
        public string? code { get; set; }
        public int? order_id { get; set; }
        public int? manager_id { get; set; }
        public string? status { get; set; }
        public string? prod_kind { get; set; }
        public string? prod_method { get; set; }
        public int? product_type_id { get; set; }
        public int? sub_product_id { get; set; }
        public int sub_product_used_qty { get; set; }
        public int nvl_qty { get; set; }
        public bool? is_full_process { get; set; }
        public bool? is_priority { get; set; }
        public DateTime? created_at { get; set; }
        public DateTime? planned_start_date { get; set; }
        public DateTime? planned_end_date { get; set; }
        public DateTime? actual_start_date { get; set; }
        public DateTime? end_date { get; set; }
        public string? group_process_codes { get; set; }
        public int group_total_qty { get; set; }
        public string? production_approval_flow { get; set; }
        public string? import_recieve_path { get; set; }
        public string? gm_note { get; set; }
        public string? mgr_note { get; set; }
        public string? gm_proposed_method { get; set; }
        public string? note { get; set; }
    }

    /// <summary>task_log dáº¡ng nháº¹.</summary>
    public class TaskLogRow
    {
        public int log_id { get; set; }
        public int? task_id { get; set; }
        public string? action_type { get; set; }
        public int qty_good { get; set; }
        public DateTime? log_time { get; set; }
        public string? reason { get; set; }
        public string? material_usage_json { get; set; }
        public string? report_image_url { get; set; }
        public int? scanned_by_user_id { get; set; }
        public string? scanned_code { get; set; }
        public string? reference_input_json { get; set; }
        public string? output_json { get; set; }
    }

    /// <summary>stock_move dáº¡ng nháº¹.</summary>
    public class StockMoveRow
    {
        public int move_id { get; set; }
        public string? code { get; set; }
        public decimal? qty { get; set; }
        public string? type { get; set; }
        public string? ref_doc { get; set; }
        public int? material_id { get; set; }
        public DateTime? move_date { get; set; }
    }

    /// <summary>Tá»“n kho cá»§a material theo code.</summary>
    public class MaterialStockRow
    {
        public int material_id { get; set; }
        public string? code { get; set; }
        public string? name { get; set; }
        public string? unit { get; set; }
        public decimal? stock_qty { get; set; }
        public decimal? min_stock { get; set; }
        public decimal? cost_price { get; set; }
        public string? type { get; set; }
    }

    /// <summary>NÄƒng lá»±c mÃ¡y theo process.</summary>
    public class MachineCapacityRow
    {
        public int machine_id { get; set; }
        public string? machine_code { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
        public int capacity_per_hour { get; set; }
        public bool is_active { get; set; }
        public int quantity { get; set; }
    }

    /// <summary>cost_estimate dáº¡ng nháº¹ (production execution).</summary>
    public class CostEstimateRow
    {
        public int estimate_id { get; set; }
        public int order_request_id { get; set; }
        public bool is_active { get; set; }
        public decimal? sheets_total { get; set; }
        public decimal? sheets_required { get; set; }
        public int? n_up { get; set; }
        public decimal? total_area_m2 { get; set; }
        public string? production_processes { get; set; }
        public DateTime? desired_delivery_date { get; set; }
        public decimal? wave_sheets_required { get; set; }
        public decimal? wave_sheets_used { get; set; }
        public decimal? final_total_cost { get; set; }
    }

    /// <summary>cost_estimate_process dáº¡ng nháº¹.</summary>
    public class ProcessCostRow
    {
        public int process_cost_id { get; set; }
        public int? estimate_id { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
        public decimal quantity { get; set; }
        public decimal total_cost { get; set; }
        public decimal unit_price { get; set; }
    }

    /// <summary>Tá»“n kho bÃ¡n thÃ nh pháº©m.</summary>
    public class SubProductStockRow
    {
        public int id { get; set; }
        public int product_type_id { get; set; }
        public int? width { get; set; }
        public int? length { get; set; }
        public string? product_process { get; set; }
        public int quantity { get; set; }
        public bool is_active { get; set; }
        public bool is_imported { get; set; }
        public string? paper_material_code { get; set; }
        public string? wave_material_code { get; set; }
        public string? coating_material_code { get; set; }
        public string? lamination_material_code { get; set; }
        public string? material_signature { get; set; }
        public int? cost_estimate_id { get; set; }
        public decimal unit_cost_to_stage { get; set; }
        public decimal total_cost_to_stage { get; set; }
    }

    /// <summary>Váº­t tÆ° theo BOM cá»§a order.</summary>
    public class BomMaterialRow
    {
        public int order_item_id { get; set; }
        public int material_id { get; set; }
        public string? code { get; set; }
        public string? material_name { get; set; }
        public string? unit { get; set; }
        public decimal? qty { get; set; }
        public decimal? stock_qty { get; set; }
    }

    /// <summary>Process code cá»§a product type.</summary>
    public class ProcessCodeRow
    {
        public int? process_id { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
        public int? seq_num { get; set; }
    }
}

namespace AMMS.Infrastructure.Models
{
    /// <summary>Task kèm process_code (dùng để dò route công đoạn).</summary>
    public sealed class TaskProcessStatusRow
    {
        public string? process_code { get; set; }
        public string? status { get; set; }
        public DateTime? end_time { get; set; }
    }
}

namespace AMMS.Infrastructure.Models
{
    /// <summary>Task entity kèm process_code (giữ entity để mutate).</summary>
    public sealed class TaskProcessCodeEntityRow
    {
        public task Task { get; set; } = null!;
        public string? process_code { get; set; }
    }
}
