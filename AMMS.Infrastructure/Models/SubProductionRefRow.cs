namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Production SUB/BOTH cua mot order, kem sub_product_id da chuan hoa.
    /// </summary>
    public sealed class SubProductionRefRow
    {
        public int prod_id { get; set; }
        public int sub_id { get; set; }
    }
}
