namespace AMMS.Infrastructure.Models
{
    /// <summary>
    /// Dong rut gon cua task trong flow san xuat (dung cho tinh toan QR).
    /// </summary>
    public sealed class TaskFlowRefRow
    {
        public int task_id { get; set; }
        public int? seq_num { get; set; }
        public string? process_code { get; set; }
        public string? process_name { get; set; }
    }

    /// <summary>
    /// Log Finished rut gon de tinh san luong ban in (material_usage_json).
    /// </summary>
    public sealed class FinishedUsageLogRow
    {
        public int? task_id { get; set; }
        public string? material_usage_json { get; set; }
    }
}
