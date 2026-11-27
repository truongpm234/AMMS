using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AMMS.Infrastructure.Repositories
{
    public class AuditLogRepository : IAuditLogRepository
    {
        private readonly AppDbContext _db;
        private readonly ILogger<AuditLogRepository> _logger;

        public AuditLogRepository(AppDbContext db, ILogger<AuditLogRepository> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task WriteAsync(audit_log entry, CancellationToken ct = default)
        {
            try
            {
                await _db.audit_log.AddAsync(entry, ct);
                await _db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                // Audit KHÔNG được làm hỏng luồng nghiệp vụ chính.
                // Chỉ log lại để truy vết sau.
                _logger.LogError(
                    ex,
                    "Ghi audit_log thất bại. action={Action}, entity={Entity}, entity_id={EntityId}",
                    entry.action,
                    entry.entity,
                    entry.entity_id);
            }
        }

        /// <summary>
        /// Ghi audit cho job hệ thống (Hangfire): user_id = null, note = "system job: {jobName}".
        /// </summary>
        public Task WriteSystemJobAsync(
            string jobName,
            string action,
            string? entity = null,
            string? entityId = null,
            string? detail = null,
            CancellationToken ct = default)
        {
            var note = "system job: " + (jobName ?? "unknown");
            if (!string.IsNullOrWhiteSpace(detail))
                note += " | " + detail;

            if (note.Length > 1000)
                note = note.Substring(0, 1000);

            return WriteAsync(new audit_log
            {
                user_id = null,
                user_name = "SYSTEM",
                role_id = null,
                action = action,
                entity = entity,
                entity_id = entityId,
                note = note,
                http_method = null,
                path = null,
                created_at = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)
            }, ct);
        }

        /// <summary>
        /// Xoá bản ghi audit cũ hơn retentionDays ngày. Dùng cho job dọn dẹp định kỳ.
        /// </summary>
        public async Task<int> DeleteOlderThanAsync(int retentionDays, CancellationToken ct = default)
        {
            if (retentionDays <= 0)
                return 0;

            var cutoff = DateTime.SpecifyKind(
                DateTime.UtcNow.AddDays(-retentionDays),
                DateTimeKind.Unspecified);

            try
            {
                // ExecuteDelete không load entity -> hiệu quả với bảng lớn
                return await _db.audit_log
                    .Where(x => x.created_at < cutoff)
                    .ExecuteDeleteAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Xoá audit_log cũ thất bại. retentionDays={Days}", retentionDays);
                return 0;
            }
        }

        public async Task<(List<audit_log> Items, int Total)> QueryAsync(
            int? userId,
            string? entity,
            string? entityId,
            DateTime? from,
            DateTime? to,
            int page,
            int pageSize,
            CancellationToken ct = default)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 200) pageSize = 200;

            var q = _db.audit_log.AsNoTracking().AsQueryable();

            if (userId.HasValue)
                q = q.Where(x => x.user_id == userId.Value);

            if (!string.IsNullOrWhiteSpace(entity))
                q = q.Where(x => x.entity == entity);

            if (!string.IsNullOrWhiteSpace(entityId))
                q = q.Where(x => x.entity_id == entityId);

            if (from.HasValue)
                q = q.Where(x => x.created_at >= from.Value);

            if (to.HasValue)
                q = q.Where(x => x.created_at <= to.Value);

            var total = await q.CountAsync(ct);

            var items = await q
                .OrderByDescending(x => x.audit_id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            return (items, total);
        }
    }
}
