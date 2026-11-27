using AMMS.Infrastructure.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AMMS.API.Controllers
{
    /// <summary>
    /// Truy vấn nhật ký thao tác hệ thống (audit trail). Chỉ admin được xem.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = "admin")]
    public class AuditLogsController : ControllerBase
    {
        private readonly IAuditLogRepository _repo;

        public AuditLogsController(IAuditLogRepository repo)
        {
            _repo = repo;
        }

        /// <summary>
        /// Tra cứu nhật ký (phân trang). Ví dụ:
        /// GET /api/AuditLogs?userId=40&amp;entity=BaseConfigs&amp;from=2026-01-01&amp;page=1&amp;pageSize=50
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Query(
            [FromQuery] int? userId,
            [FromQuery] string? entity,
            [FromQuery] string? entityId,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            CancellationToken ct = default)
        {
            var (items, total) = await _repo.QueryAsync(
                userId, entity, entityId, from, to, page, pageSize, ct);

            return Ok(new
            {
                page,
                pageSize,
                total,
                totalPages = pageSize > 0 ? (int)Math.Ceiling(total / (double)pageSize) : 0,
                data = items
            });
        }
    }
}
