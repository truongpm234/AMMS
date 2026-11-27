using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Infrastructure.Repositories
{
    public class StockMoveRepository : IStockMoveRepository
    {
        private readonly AppDbContext _db;

        public StockMoveRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResultLite<stock_move>> GetPagedAsync(
            int page,
            int pageSize,
            int? materialId = null,
            string? type = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? userId = null,
            string? keyword = null,
            CancellationToken ct = default)
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 10;
            if (pageSize > 200) pageSize = 200;

            var q = _db.stock_moves.AsNoTracking().AsQueryable();

            if (materialId.HasValue)
                q = q.Where(x => x.material_id == materialId.Value);

            if (!string.IsNullOrWhiteSpace(type))
            {
                var t = type.Trim().ToUpperInvariant();
                q = q.Where(x => x.type != null && x.type.ToUpper() == t);
            }

            if (fromDate.HasValue)
                q = q.Where(x => x.move_date >= fromDate.Value);

            if (toDate.HasValue)
                q = q.Where(x => x.move_date <= toDate.Value);

            if (userId.HasValue)
                q = q.Where(x => x.user_id == userId.Value);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim().ToLower();
                q = q.Where(x =>
                    (x.ref_doc != null && x.ref_doc.ToLower().Contains(k)) ||
                    (x.note != null && x.note.ToLower().Contains(k)));
            }

            var rows = await q
                .OrderByDescending(x => x.move_date)
                .ThenByDescending(x => x.move_id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize + 1)
                .ToListAsync(ct);

            var hasNext = rows.Count > pageSize;

            if (hasNext)
                rows.RemoveAt(rows.Count - 1);

            // Tổng số bản ghi để FE hiện được "Trang x/y".
            var total = await q.CountAsync(ct);

            return new PagedResultLite<stock_move>
            {
                Page = page,
                PageSize = pageSize,
                HasNext = hasNext,
                Data = rows,
                Total = total,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize)
            };
        }

        /// <summary>
        /// Tổng hợp biến động kho theo vật tư (IN / OUT / RETURN).
        /// Chỉ lấy các dòng có material_id (bỏ qua biến động của sub_product).
        /// </summary>
        public async Task<List<StockMoveAggregateRow>> GetSummaryAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default)
        {
            var q = _db.stock_moves.AsNoTracking().Where(x => x.material_id != null);

            if (fromDate.HasValue)
                q = q.Where(x => x.move_date >= fromDate.Value);

            if (toDate.HasValue)
                q = q.Where(x => x.move_date <= toDate.Value);

            var grouped = await q
                .GroupBy(x => x.material_id!.Value)
                .Select(g => new
                {
                    material_id = g.Key,
                    total_in = g.Where(x => x.type != null && x.type.ToUpper() == "IN")
                                .Sum(x => x.qty ?? 0m),
                    total_out = g.Where(x => x.type != null && x.type.ToUpper() == "OUT")
                                 .Sum(x => x.qty ?? 0m),
                    total_return = g.Where(x => x.type != null && x.type.ToUpper() == "RETURN")
                                    .Sum(x => x.qty ?? 0m),
                    move_count = g.Count()
                })
                .ToListAsync(ct);

            if (grouped.Count == 0)
                return new List<StockMoveAggregateRow>();

            var ids = grouped.Select(x => x.material_id).ToList();

            var materials = await _db.materials
                .AsNoTracking()
                .Where(m => ids.Contains(m.material_id))
                .Select(m => new { m.material_id, m.code, m.name, m.unit })
                .ToListAsync(ct);

            var map = materials.ToDictionary(x => x.material_id);

            return grouped.Select(g =>
            {
                map.TryGetValue(g.material_id, out var m);

                return new StockMoveAggregateRow
                {
                    material_id = g.material_id,
                    material_code = m?.code,
                    material_name = m?.name,
                    unit = m?.unit,
                    total_in = g.total_in,
                    total_out = g.total_out,
                    total_return = g.total_return,
                    move_count = g.move_count
                };
            })
            .OrderByDescending(x => x.total_in + x.total_return - x.total_out)
            .ToList();
        }
    }
}
