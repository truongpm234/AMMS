using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Dòng BOM (order_item x bom x material) dùng để tính mức sẵn sàng vật tư.
    /// </summary>
    public sealed class BomReadinessRow
    {
        public int order_qty { get; set; }
        public int? material_id { get; set; }
        public string? bom_material_code { get; set; }
        public string? bom_material_name { get; set; }
        public string? bom_unit { get; set; }
        public decimal? qty_total { get; set; }
        public decimal? qty_per_product { get; set; }
        public decimal? wastage_percent { get; set; }
        public bool material_exists { get; set; }
        public string? db_material_code { get; set; }
        public string? db_material_name { get; set; }
        public string? db_unit { get; set; }
        public decimal stock_qty { get; set; }
    }
}
