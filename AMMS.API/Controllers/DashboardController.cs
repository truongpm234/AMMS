using AMMS.Application.Interfaces;
using AMMS.Shared.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AMMS.API.Controllers
{
    /// <summary>
    /// Dashboard quản trị hệ thống.
    ///
    /// Trả về một snapshot duy nhất gồm KPI, xu hướng, phân bố trạng thái,
    /// tải máy, vật tư dưới định mức, đơn sắp tới hạn, công đoạn quá hạn
    /// và danh sách cảnh báo — đủ để FE render toàn bộ trang dashboard
    /// bằng một lần gọi.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Tags("Dashboard")]
    [Authorize(Policy = "admin,manager")]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _service;

        public DashboardController(IDashboardService service) => _service = service;

        /// <summary>
        /// Snapshot dashboard.
        /// GET /api/Dashboard/overview?fromDate=2026-01-01&amp;toDate=2026-12-31
        /// Không truyền khoảng ngày → mặc định 30 ngày gần nhất.
        /// </summary>
        [HttpGet("overview")]
        public async Task<IActionResult> GetOverview(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            CancellationToken ct = default)
        {
            var result = await _service.GetOverviewAsync(fromDate, toDate, ct);
            return Ok(result);
        }

        /// <summary>
        /// Chỉ lấy phần KPI — nhẹ hơn cho widget tự refresh mỗi vài giây.
        /// </summary>
        [HttpGet("kpi")]
        public async Task<IActionResult> GetKpi(CancellationToken ct = default)
        {
            var result = await _service.GetOverviewAsync(null, null, ct);
            return Ok(result.kpi);
        }

        /// <summary>
        /// Chỉ lấy danh sách cảnh báo vận hành — dùng cho badge trên header.
        /// </summary>
        [HttpGet("alerts")]
        public async Task<IActionResult> GetAlerts(CancellationToken ct = default)
        {
            var result = await _service.GetOverviewAsync(null, null, ct);
            return Ok(result.alerts);
        }

        /// <summary>
        /// Thời điểm server tạo số liệu (giờ VN) — dùng để FE hiển thị
        /// "cập nhật lúc ..." và phát hiện lệch múi giờ.
        /// </summary>
        [HttpGet("health")]
        [AllowAnonymous]
        public IActionResult GetHealth()
        {
            var now = AppTime.NowVnUnspecified();

            return Ok(new
            {
                server_time_vn = now,
                server_time_utc = DateTime.UtcNow,
                timezone_offset_hours = 7,
            });
        }
    }
}