namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Hinh dang (shape) cua order de chuan hoa sub_product: print size cua request
    /// va fallback kich thuoc tu order_item.
    /// </summary>
    public sealed class SubProductOrderShapeRow
    {
        public int? product_type_id { get; set; }
        public int? print_width { get; set; }
        public int? print_length { get; set; }
        public int? item_width { get; set; }
        public int? item_length { get; set; }
    }
}
