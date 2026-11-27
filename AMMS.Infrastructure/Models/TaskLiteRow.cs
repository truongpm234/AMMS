namespace AMMS.Infrastructure.Models
{
    /// <summary>Thong tin rut gon cua task (dung cho decode QR token).</summary>
    public sealed class TaskLiteRow
    {
        public int task_id { get; set; }
        public int? prod_id { get; set; }
        public string? name { get; set; }
    }
}
