using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn projection cho master data / BOM / tồn kho (ProductionService).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<List<ProcessCodeRow>> GetProcessCodesByProductTypeIdAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.product_type_processes
                .AsNoTracking()
                .Where(x => x.product_type_id == productTypeId && (x.is_active ?? true))
                .OrderBy(x => x.seq_num)
                .Select(x => new ProcessCodeRow
                {
                    process_id = x.process_id,
                    process_code = x.process_code,
                    process_name = x.process_name,
                    seq_num = x.seq_num
                })
                .ToListAsync(ct);
        }

        public Task<List<MaterialStockRow>> GetMaterialStockRowsAsync(IEnumerable<string>? codes, CancellationToken ct = default)
        {
            var list = (codes ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .ToList();

            var query = _db.materials.AsNoTracking();

            if (list.Count > 0)
                query = query.Where(x => list.Contains(x.code));

            return query
                .Select(x => new MaterialStockRow
                {
                    material_id = x.material_id,
                    code = x.code,
                    name = x.name,
                    unit = x.unit,
                    stock_qty = x.stock_qty,
                    min_stock = x.min_stock,
                    cost_price = x.cost_price,
                    type = x.type
                })
                .ToListAsync(ct);
        }

        public Task<List<MachineCapacityRow>> GetMachineCapacityRowsAsync(CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .Where(x => x.is_active)
                .OrderBy(x => x.machine_code)
                .Select(x => new MachineCapacityRow
                {
                    machine_id = x.machine_id,
                    machine_code = x.machine_code,
                    process_code = x.process_code,
                    process_name = x.process_name,
                    capacity_per_hour = x.capacity_per_hour,
                    is_active = x.is_active,
                    quantity = x.quantity
                })
                .ToListAsync(ct);
        }

        public Task<List<CostEstimateRow>> GetEstimateRowsByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _db.cost_estimates
                .AsNoTracking()
                .Where(x => x.order_request_id == orderRequestId)
                .OrderByDescending(x => x.is_active)
                .ThenByDescending(x => x.estimate_id)
                .Select(x => new CostEstimateRow
                {
                    estimate_id = x.estimate_id,
                    order_request_id = x.order_request_id,
                    is_active = x.is_active,
                    sheets_total = x.sheets_total,
                    sheets_required = x.sheets_required,
                    n_up = x.n_up,
                    total_area_m2 = x.total_area_m2,
                    production_processes = x.production_processes,
                    desired_delivery_date = x.desired_delivery_date,
                    wave_sheets_required = x.wave_sheets_required,
                    wave_sheets_used = x.wave_sheets_used,
                    final_total_cost = x.final_total_cost
                })
                .ToListAsync(ct);
        }

        public Task<List<ProcessCostRow>> GetProcessCostRowsAsync(int estimateId, CancellationToken ct = default)
        {
            return _db.cost_estimate_processes
                .AsNoTracking()
                .Where(x => x.estimate_id == estimateId)
                .Select(x => new ProcessCostRow
                {
                    process_cost_id = x.process_cost_id,
                    estimate_id = x.estimate_id,
                    process_code = x.process_code,
                    process_name = x.process_name,
                    quantity = x.quantity,
                    total_cost = x.total_cost,
                    unit_price = x.unit_price
                })
                .ToListAsync(ct);
        }

        public Task<List<SubProductStockRow>> GetSubProductStockRowsAsync(int productTypeId, CancellationToken ct = default)
        {
            return _db.sub_products
                .AsNoTracking()
                .Where(x =>
                    x.product_type_id == productTypeId &&
                    x.is_active &&
                    x.is_imported &&
                    x.quantity > 0)
                .OrderByDescending(x => x.quantity)
                .Select(x => new SubProductStockRow
                {
                    id = x.id,
                    product_type_id = x.product_type_id,
                    width = x.width,
                    length = x.length,
                    product_process = x.product_process,
                    quantity = x.quantity,
                    is_active = x.is_active,
                    is_imported = x.is_imported,
                    paper_material_code = x.paper_material_code,
                    wave_material_code = x.wave_material_code,
                    coating_material_code = x.coating_material_code,
                    lamination_material_code = x.lamination_material_code,
                    material_signature = x.material_signature,
                    cost_estimate_id = x.cost_estimate_id,
                    unit_cost_to_stage = x.unit_cost_to_stage,
                    total_cost_to_stage = x.total_cost_to_stage
                })
                .ToListAsync(ct);
        }

        public Task<List<BomMaterialRow>> GetBomMaterialRowsAsync(int orderId, CancellationToken ct = default)
        {
            return (
                from oi in _db.order_items.AsNoTracking()
                join b in _db.boms.AsNoTracking() on oi.item_id equals b.order_item_id
                join m in _db.materials.AsNoTracking() on b.material_id equals m.material_id into mj
                from m in mj.DefaultIfEmpty()
                where oi.order_id == orderId
                select new BomMaterialRow
                {
                    order_item_id = oi.item_id,
                    material_id = b.material_id ?? 0,
                    code = m != null ? m.code : b.material_code,
                    material_name = m != null ? m.name : b.material_name,
                    unit = m != null ? m.unit : b.unit,
                    qty = b.qty_total,
                    stock_qty = m != null ? m.stock_qty : null
                }
            ).ToListAsync(ct);
        }

        public Task<order_item?> GetFirstOrderItemTrackingAsync(int orderId, CancellationToken ct = default)
        {
            return _db.order_items
                .AsNoTracking()
                .Where(x => x.order_id == orderId)
                .OrderBy(x => x.item_id)
                .FirstOrDefaultAsync(ct);
        }
    }
}
