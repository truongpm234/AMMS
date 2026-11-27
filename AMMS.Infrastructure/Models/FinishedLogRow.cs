namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Log Finished rut gon (task_id, qty_good, thoi diem) de tinh san luong thuc te.
    /// </summary>
    public sealed class FinishedLogRow
    {
        public int task_id { get; set; }
        public int qty_good { get; set; }
        public DateTime? log_time { get; set; }
        public int log_id { get; set; }
    }
}
