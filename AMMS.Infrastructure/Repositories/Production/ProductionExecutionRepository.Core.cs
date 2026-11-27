using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories.Production
{
    /// <summary>
    /// Phần lõi của IProductionExecutionRepository: transaction/save + entity tracking helpers.
    /// Query của từng aggregate nằm trong các file partial cùng namespace.
    /// </summary>
    public partial class ProductionExecutionRepository : IProductionExecutionRepository
    {
        private readonly AppDbContext _db;

        public ProductionExecutionRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> action,
            CancellationToken ct = default)
        {
            var strategy = _db.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(() => action(ct));
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
            => _db.SaveChangesAsync(ct);

        public Task AddProductionAsync(production entity)
            => _db.productions.AddAsync(entity).AsTask();

        public void UpdateProduction(production entity)
            => _db.productions.Update(entity);

        public void RemoveTasks(IEnumerable<task> tasks)
            => _db.tasks.RemoveRange(tasks);

        public async Task AddTasksAsync(IEnumerable<task> tasks)
            => await _db.tasks.AddRangeAsync(tasks);

        public Task AddTaskLogAsync(task_log log)
            => _db.task_logs.AddAsync(log).AsTask();

        public Task AddProdOrderAsync(prod_order entity)
            => _db.prod_orders.AddAsync(entity).AsTask();

        public Task AddTaskQtyAsync(task_qty entity)
            => _db.task_qtys.AddAsync(entity).AsTask();

        public Task AddNotificationAsync(notification entity)
            => _db.notifications.AddAsync(entity).AsTask();

        public void UpdateNotification(notification entity)
            => _db.notifications.Update(entity);
    }
}
