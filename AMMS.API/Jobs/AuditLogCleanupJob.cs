using AMMS.Infrastructure.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AMMS.API.Jobs
{
    /// <summary>
    /// Job dọn dẹp audit_log: xoá các bản ghi cũ hơn N ngày (mặc định 365 = 1 năm).
    /// Chạy hằng ngày lúc 02:00 (giờ VN) để tránh giờ cao điểm.
    ///
    /// Cấu hình: AuditLog:RetentionDays (mặc định 365). Đặt 0 để tắt việc xoá.
    /// </summary>
    public class AuditLogCleanupJob
    {
        private readonly IAuditLogRepository _auditRepo;
        private readonly IConfiguration _cfg;
        private readonly ILogger<AuditLogCleanupJob> _logger;

        public AuditLogCleanupJob(
            IAuditLogRepository auditRepo,
            IConfiguration cfg,
            ILogger<AuditLogCleanupJob> logger)
        {
            _auditRepo = auditRepo;
            _cfg = cfg;
            _logger = logger;
        }

        public async Task RunAsync(CancellationToken ct = default)
        {
            var retentionDays = _cfg.GetValue("AuditLog:RetentionDays", 365);

            if (retentionDays <= 0)
            {
                _logger.LogInformation("[AuditLogCleanupJob] Tắt dọn dẹp (RetentionDays={Days})", retentionDays);
                return;
            }

            try
            {
                var deleted = await _auditRepo.DeleteOlderThanAsync(retentionDays, ct);

                _logger.LogInformation(
                    "[AuditLogCleanupJob] Đã xoá {Deleted} bản ghi audit cũ hơn {Days} ngày",
                    deleted, retentionDays);

                // Chỉ ghi audit khi thực sự có xoá, tránh làm phình bảng mỗi ngày
                if (deleted > 0)
                {
                    await _auditRepo.WriteSystemJobAsync(
                        jobName: nameof(AuditLogCleanupJob),
                        action: "PURGE",
                        entity: "audit_log",
                        detail: $"deleted={deleted}, retentionDays={retentionDays}",
                        ct: ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AuditLogCleanupJob] Thất bại");
            }
        }
    }
}
