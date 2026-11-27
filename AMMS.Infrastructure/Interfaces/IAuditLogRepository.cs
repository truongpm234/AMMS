using AMMS.Infrastructure.Entities;

namespace AMMS.Infrastructure.Interfaces
{
    /// <summary>
    /// Ghi và truy vấn nhật ký thao tác (audit trail).
    /// </summary>
    public interface IAuditLogRepository
    {
        /// <summary>Ghi 1 bản ghi audit. Không throw nếu DB lỗi (audit không được làm hỏng nghiệp vụ).</summary>
        Task WriteAsync(audit_log entry, CancellationToken ct = default);

        /// <summary>
        /// Ghi audit cho job hệ thống (Hangfire).
        /// user_id để null nhưng note = "system job: {jobName}" để phân biệt với thao tác người dùng.
        /// </summary>
        Task WriteSystemJobAsync(
            string jobName,
            string action,
            string? entity = null,
            string? entityId = null,
            string? detail = null,
            CancellationToken ct = default);

        /// <summary>
        /// Xoá các bản ghi audit cũ hơn số ngày chỉ định.
        /// Trả về số dòng đã xoá.
        /// </summary>
        Task<int> DeleteOlderThanAsync(int retentionDays, CancellationToken ct = default);

        /// <summary>Truy vấn nhật ký có phân trang, lọc theo user / entity / khoảng thời gian.</summary>
        Task<(List<audit_log> Items, int Total)> QueryAsync(
            int? userId,
            string? entity,
            string? entityId,
            DateTime? from,
            DateTime? to,
            int page,
            int pageSize,
            CancellationToken ct = default);
    }
}

