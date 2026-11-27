using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Dữ liệu nguồn (order + order_request + order_item đầu tiên) để dựng bảng vật tư của một order.
    /// </summary>
    public sealed class OrderMaterialsSource
    {
        public order Order { get; set; } = null!;
        public order_request Request { get; set; } = null!;

        public int? ItemLengthMm { get; set; }
        public int? ItemWidthMm { get; set; }
    }
}
