using AMMS.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AMMS.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class StockMovesController : ControllerBase
    {
        private readonly IStockMoveService _service;

        public StockMovesController(IStockMoveService service)
        {
            _service = service;
        }

        [HttpGet("paged")]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] int? materialId = null,
            [FromQuery] string? type = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? userId = null,
            [FromQuery] string? keyword = null,
            CancellationToken ct = default)
        {
            var result = await _service.GetPagedAsync(
                page, pageSize, materialId, type, fromDate, toDate, userId, keyword, ct);

            return Ok(result);
        }

        /// <summary>
        /// Tổng hợp nhập / xuất / hoàn trả theo từng vật tư trong khoảng ngày.
        /// Dùng cho báo cáo kho: GET /api/StockMoves/summary?fromDate=2026-01-01&amp;toDate=2026-12-31
        /// </summary>
        [HttpGet("summary")]
        [Authorize(Policy = "admin,manager")]
        public async Task<IActionResult> GetSummary(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            CancellationToken ct = default)
        {
            var result = await _service.GetSummaryAsync(fromDate, toDate, ct);
            return Ok(result);
        }
    }
}
