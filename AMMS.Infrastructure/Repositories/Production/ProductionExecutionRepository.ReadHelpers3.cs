using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn trạng thái task theo process_code (ProductionService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<TaskProcessStatusRow>> GetTasksWithProcessCodesByProdIdAsync(int prodId, CancellationToken ct = default)
        {
            return (
                from t in _db.tasks.AsNoTracking()
                join pp0 in _db.product_type_processes.AsNoTracking()
                    on t.process_id equals pp0.process_id into ppj
                from pp in ppj.DefaultIfEmpty()
                where t.prod_id == prodId
                orderby t.seq_num, t.task_id
                select new TaskProcessStatusRow
                {
                    process_code = pp != null ? pp.process_code : null,
                    status = t.status,
                    end_time = t.end_time
                }
            ).ToListAsync(ct);
        }

        public Task<sub_product?> GetSubProductEntityByIdTrackingAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .FirstOrDefaultAsync(x => x.id == subProductId, ct);
        }

        public Task<sub_product?> GetSubProductEntityWithTypeByIdTrackingAsync(int subProductId, CancellationToken ct = default)
        {
            return _db.sub_products
                .Include(x => x.product_type)
                .FirstOrDefaultAsync(x => x.id == subProductId, ct);
        }

        public Task<List<BomReadinessRow>> GetBomReadinessRowsAsync(int orderId, int? overrideOrderQty, CancellationToken ct = default)
        {
            return (
                from oi in _db.order_items.AsNoTracking()
                join b in _db.boms.AsNoTracking() on oi.item_id equals b.order_item_id
                join m in _db.materials.AsNoTracking() on b.material_id equals m.material_id into mj
                from m in mj.DefaultIfEmpty()
                where oi.order_id == orderId
                select new BomReadinessRow
                {
                    order_qty = overrideOrderQty.HasValue && overrideOrderQty.Value > 0
                        ? overrideOrderQty.Value
                        : oi.quantity,
                    material_id = b.material_id,
                    bom_material_code = b.material_code,
                    bom_material_name = b.material_name,
                    bom_unit = b.unit,
                    qty_total = b.qty_total,
                    qty_per_product = b.qty_per_product,
                    wastage_percent = b.wastage_percent,
                    material_exists = m != null,
                    db_material_code = m != null ? m.code : null,
                    db_material_name = m != null ? m.name : null,
                    db_unit = m != null ? m.unit : null,
                    stock_qty = m != null ? (m.stock_qty ?? 0m) : 0m
                }
            ).ToListAsync(ct);
        }
    }
}
