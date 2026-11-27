using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Models
{
    /// <summary>Order thanh vien cua GROUP production (kem code + status order).</summary>
    public sealed class GroupMemberOrderDtoRow
    {
        public int order_id { get; set; }
        public string? order_code { get; set; }
        public int single_prod_id { get; set; }
        public int qty { get; set; }
        public string? status { get; set; }
    }

    /// <summary>Phan bo san luong (task_qty) theo order trong mot group task.</summary>
    public sealed class GroupTaskQtyAllocationRow
    {
        public int group_task_id { get; set; }
        public int order_id { get; set; }
        public string? order_code { get; set; }
        public int? single_task_id { get; set; }
        public int qty_good { get; set; }
        public string? output_json { get; set; }
    }

    /// <summary>Production SPLIT (thuc the) sau khi group ket thuc.</summary>
    public sealed class GroupSplitProductionRow
    {
        public production Production { get; set; } = null!;
    }

    /// <summary>Task kem process_code + dau hieu xac nhan ban thanh pham.</summary>
    public sealed class TaskConfirmSubRow
    {
        public string? process_code { get; set; }
        public string? status { get; set; }
        public DateTime? end_time { get; set; }
        public bool? is_taken_sub_product { get; set; }
        public string? reason { get; set; }
    }

    /// <summary>Task rut gon (id, prod_id, process_code, ten, status, thoi gian) de xet da bat dau.</summary>
    public sealed class ProdMethodTaskRow
    {
        public int task_id { get; set; }
        public int prod_id { get; set; }
        public string? process_code { get; set; }
        public string? task_name { get; set; }
        public string? status { get; set; }
        public DateTime? start_time { get; set; }
        public DateTime? end_time { get; set; }
    }

    /// <summary>Order + production SINGLE + order_item dau tien.</summary>
    public sealed class OrderSingleProdItemRow
    {
        public order Order { get; set; } = null!;
        public production SingleProd { get; set; } = null!;
        public order_item? Item { get; set; }
    }
}
