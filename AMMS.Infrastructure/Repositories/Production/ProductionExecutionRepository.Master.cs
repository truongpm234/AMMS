using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Truy vấn LINQ/EF Core cho entity phụ trợ (sub_product, estimate_config, machine, product_type).
    /// </summary>
    public partial class ProductionExecutionRepository
    {
        public Task<sub_product?> GetSubProductByCodeAsync(string code, CancellationToken ct = default)
        {
            var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();

            return _db.sub_products
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.product_process != null && x.product_process.Trim().ToUpper() == normalized, ct);
        }

        public Task<List<sub_product>> GetSubProductsWithTrackingByCodesAsync(IEnumerable<string> codes, CancellationToken ct = default)
        {
            var normalized = (codes ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            return _db.sub_products
                .Where(x => x.product_process != null && normalized.Contains(x.product_process.Trim().ToUpper()))
                .ToListAsync(ct);
        }

        public Task<List<estimate_config>> GetEstimateConfigsAsync(CancellationToken ct = default)
        {
            return _db.estimate_config
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public Task<List<machine>> GetMachinesAsync(CancellationToken ct = default)
        {
            return _db.machines
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public Task<List<product_type>> GetProductTypesAsync(CancellationToken ct = default)
        {
            return _db.product_types
                .AsNoTracking()
                .ToListAsync(ct);
        }
    }
}
