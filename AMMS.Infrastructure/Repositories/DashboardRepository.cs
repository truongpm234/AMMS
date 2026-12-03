using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.DTOs.Dashboard;
using AMMS.Shared.Helpers;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories
{
    /// <summary>
    /// Tổng hợp số liệu cho dashboard quản trị.
    ///
    /// Nguyên tắc:
    ///  - Mọi mốc thời gian dùng AppTime (giờ VN) để khớp dữ liệu trong DB.
    ///  - Chỉ đọc (AsNoTracking), không ghi.
    ///  - Mỗi widget là một truy vấn riêng để tránh JOIN chéo bùng nổ số dòng.
    /// </summary>
    public class DashboardRepository : IDashboardRepository
    {
        private readonly AppDbContext _db;

        /// <summary>Số ngày mặc định khi client không truyền khoảng thời gian.</summary>
        private const int DefaultRangeDays = 30;

        /// <summary>Ngưỡng cảnh báo đơn sắp tới hạn (ngày).</summary>
        private const int UpcomingDeliveryDays = 7;

        /// <summary>Số dòng tối đa trả về cho các danh sách chi tiết.</summary>
        private const int DetailListLimit = 20;

        // ---------------------------------------------------------------------
        // Tập trạng thái thực tế trong DB (không có enum tập trung trong code,
        // các giá trị dưới đây lấy từ chính nơi ghi status trong service).
        // ---------------------------------------------------------------------

        /// <summary>task.status: Unassigned → Ready → Finished.</summary>
        private static readonly string[] TaskRunningStatuses = { "Ready" };
        private static readonly string[] TaskPendingStatuses = { "Unassigned" };
        private static readonly string[] TaskFinishedStatuses = { "Finished" };

        /// <summary>order.status: Pending → Scheduled → InProcessing → Completed.</summary>
        private static readonly string[] OrderInProgressStatuses = { "InProcessing", "Scheduled", "Importing" };
        private static readonly string[] OrderCompletedStatuses = { "Completed" };
        private static readonly string[] OrderClosedStatuses = { "Completed", "Cancel", "Cancelled" };

        /// <summary>production.status: Pending → Scheduled → InProcessing → Completed.</summary>
        private static readonly string[] ProductionClosedStatuses = { "Completed", "Cancel", "Cancelled" };

        /// <summary>payment.status: PENDING → PAID / SUCCESS.</summary>
        private static readonly string[] PaymentPaidStatuses = { "PAID", "SUCCESS" };

        /// <summary>
        /// order_request.process_status đang chờ xử lý (chưa có báo giá / chưa phản hồi).
        /// </summary>
        private static readonly string[] RequestPendingStatuses = { "Pending", "Processing" };

        /// <summary>order_request.process_status đang chờ khách phản hồi báo giá.</summary>
        private static readonly string[] RequestWaitingStatuses = { "Waiting", "Verified" };

        public DashboardRepository(AppDbContext db) => _db = db;

        public async Task<DashboardOverviewDto> GetOverviewAsync(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken ct = default)
        {
            var now = AppTime.NowVnUnspecified();
            var today = now.Date;

            // Chuẩn hoá khoảng thời gian: mặc định 30 ngày gần nhất.
            var rangeTo = (toDate ?? now).Date;
            var rangeFrom = (fromDate ?? rangeTo.AddDays(-(DefaultRangeDays - 1))).Date;

            if (rangeFrom > rangeTo)
                (rangeFrom, rangeTo) = (rangeTo, rangeFrom);

            var rangeEndExclusive = rangeTo.AddDays(1);

            var dto = new DashboardOverviewDto
            {
                generated_at = now,
                range_from = rangeFrom,
                range_to = rangeTo,
            };

            dto.kpi = await BuildKpiAsync(rangeFrom, rangeEndExclusive, today, now, ct);
            dto.order_trend = await BuildOrderTrendAsync(rangeFrom, rangeEndExclusive, ct);
            dto.order_status_breakdown = await BuildOrderStatusBreakdownAsync(ct);
            dto.task_status_breakdown = await BuildTaskStatusBreakdownAsync(ct);
            dto.machine_load = await BuildMachineLoadAsync(now, ct);
            dto.low_stock_materials = await BuildLowStockAsync(ct);
            dto.upcoming_deliveries = await BuildUpcomingDeliveriesAsync(today, ct);
            dto.overdue_tasks = await BuildOverdueTasksAsync(now, ct);
            dto.alerts = BuildAlerts(dto);

            return dto;
        }

        // =====================================================================
        // KPI
        // =====================================================================

        private async Task<DashboardKpiDto> BuildKpiAsync(
            DateTime rangeFrom,
            DateTime rangeEndExclusive,
            DateTime today,
            DateTime now,
            CancellationToken ct)
        {
            var kpi = new DashboardKpiDto();

            // ---------- Đơn hàng ----------
            var orders = _db.orders.AsNoTracking();

            kpi.total_orders = await orders.CountAsync(ct);

            kpi.orders_in_range = await orders.CountAsync(
                o => o.order_date != null
                     && o.order_date >= rangeFrom
                     && o.order_date < rangeEndExclusive,
                ct);

            kpi.orders_in_progress = await orders.CountAsync(
                o => o.status != null && OrderInProgressStatuses.Contains(o.status), ct);

            kpi.orders_completed = await orders.CountAsync(
                o => o.status != null && OrderCompletedStatuses.Contains(o.status), ct);

            // Đơn quá hạn: có ngày giao đã qua mà chưa hoàn tất / chưa huỷ.
            kpi.orders_overdue = await orders.CountAsync(
                o => o.delivery_date != null
                     && o.delivery_date < today
                     && (o.status == null || !OrderClosedStatuses.Contains(o.status)),
                ct);

            kpi.total_order_value = await orders
                .Where(o => o.total_amount != null)
                .SumAsync(o => o.total_amount ?? 0m, ct);

            // ---------- Yêu cầu / báo giá ----------
            var requests = _db.order_requests.AsNoTracking();

            kpi.pending_requests = await requests.CountAsync(
                r => r.process_status != null && RequestPendingStatuses.Contains(r.process_status), ct);

            kpi.waiting_quotes = await requests.CountAsync(
                r => r.process_status != null && RequestWaitingStatuses.Contains(r.process_status), ct);

            // ---------- Sản xuất ----------
            var productions = _db.productions.AsNoTracking();

            kpi.active_productions = await productions.CountAsync(
                p => p.status == null || !ProductionClosedStatuses.Contains(p.status),
                ct);

            var tasks = _db.tasks.AsNoTracking();

            kpi.tasks_running = await tasks.CountAsync(
                t => t.status != null && TaskRunningStatuses.Contains(t.status), ct);

            kpi.tasks_pending = await tasks.CountAsync(
                t => t.status != null && TaskPendingStatuses.Contains(t.status), ct);

            kpi.tasks_finished = await tasks.CountAsync(
                t => t.status != null && TaskFinishedStatuses.Contains(t.status), ct);

            // Công đoạn đang chạy (Ready) nhưng đã quá planned_end_time.
            kpi.tasks_overdue = await tasks.CountAsync(
                t => t.status != null
                     && TaskRunningStatuses.Contains(t.status)
                     && t.planned_end_time != null
                     && t.planned_end_time < now,
                ct);

            // ---------- Tài chính ----------
            var payments = _db.payments.AsNoTracking();

            kpi.revenue_paid = await payments
                .Where(p => PaymentPaidStatuses.Contains(p.status))
                .SumAsync(p => p.amount, ct);

            kpi.revenue_pending = await payments
                .Where(p => p.status == "PENDING")
                .SumAsync(p => p.amount, ct);

            kpi.payments_paid_count = await payments.CountAsync(
                p => PaymentPaidStatuses.Contains(p.status), ct);

            kpi.payments_pending_count = await payments.CountAsync(
                p => p.status == "PENDING", ct);

            // ---------- Kho ----------
            var materials = _db.materials.AsNoTracking();

            kpi.materials_total = await materials.CountAsync(ct);

            kpi.materials_low_stock = await materials.CountAsync(
                m => m.min_stock != null
                     && m.min_stock > 0
                     && (m.stock_qty ?? 0) < m.min_stock,
                ct);

            kpi.materials_out_of_stock = await materials.CountAsync(
                m => (m.stock_qty ?? 0) <= 0, ct);

            // ---------- Máy ----------
            var machines = _db.machines.AsNoTracking();

            kpi.machines_total = await machines.CountAsync(ct);
            kpi.machines_active = await machines.CountAsync(m => m.is_active, ct);

            // Máy đang bận = có công đoạn đang chạy (Ready) gán cho machine_code đó.
            var busyMachineCodes = await tasks
                .Where(t => t.status != null
                            && TaskRunningStatuses.Contains(t.status)
                            && t.machine != null
                            && t.machine != "")
                .Select(t => t.machine!)
                .Distinct()
                .ToListAsync(ct);

            kpi.machines_busy_now = await machines.CountAsync(
                m => m.is_active && busyMachineCodes.Contains(m.machine_code), ct);

            // ---------- Nhân sự ----------
            var users = _db.users.AsNoTracking();

            kpi.users_total = await users.CountAsync(ct);
            kpi.users_active = await users.CountAsync(u => u.is_active == true, ct);

            return kpi;
        }

        // =====================================================================
        // Xu hướng theo ngày
        // =====================================================================

        private async Task<List<DashboardTrendPointDto>> BuildOrderTrendAsync(
            DateTime rangeFrom,
            DateTime rangeEndExclusive,
            CancellationToken ct)
        {
            // Gom theo ngày ở phía SQL, sau đó bù các ngày không có dữ liệu
            // để biểu đồ không bị đứt quãng.
            var createdRows = await _db.orders
                .AsNoTracking()
                .Where(o => o.order_date != null
                            && o.order_date >= rangeFrom
                            && o.order_date < rangeEndExclusive)
                .GroupBy(o => o.order_date!.Value.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Count = g.Count(),
                    Value = g.Sum(x => x.total_amount ?? 0m),
                })
                .ToListAsync(ct);

            var completedRows = await _db.orders
                .AsNoTracking()
                .Where(o => o.status != null
                            && OrderCompletedStatuses.Contains(o.status)
                            && o.order_date != null
                            && o.order_date >= rangeFrom
                            && o.order_date < rangeEndExclusive)
                .GroupBy(o => o.order_date!.Value.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            var createdMap = createdRows.ToDictionary(x => x.Date, x => x);
            var completedMap = completedRows.ToDictionary(x => x.Date, x => x.Count);

            var result = new List<DashboardTrendPointDto>();

            for (var d = rangeFrom; d < rangeEndExclusive; d = d.AddDays(1))
            {
                createdMap.TryGetValue(d, out var created);

                result.Add(new DashboardTrendPointDto
                {
                    date = d,
                    orders_created = created?.Count ?? 0,
                    orders_completed = completedMap.TryGetValue(d, out var done) ? done : 0,
                    order_value = created?.Value ?? 0m,
                });
            }

            return result;
        }

        // =====================================================================
        // Phân bố theo trạng thái
        // =====================================================================

        private async Task<List<DashboardBreakdownItemDto>> BuildOrderStatusBreakdownAsync(
            CancellationToken ct)
        {
            var rows = await _db.orders
                .AsNoTracking()
                .GroupBy(o => o.status)
                .Select(g => new { Key = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            return ToBreakdown(rows.Select(r => (r.Key ?? "Unknown", r.Count)));
        }

        private async Task<List<DashboardBreakdownItemDto>> BuildTaskStatusBreakdownAsync(
            CancellationToken ct)
        {
            var rows = await _db.tasks
                .AsNoTracking()
                .GroupBy(t => t.status)
                .Select(g => new { Key = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            return ToBreakdown(rows.Select(r => (r.Key ?? "Unknown", r.Count)));
        }

        /// <summary>
        /// Chuẩn hoá danh sách (key, count) thành breakdown có phần trăm,
        /// sắp xếp giảm dần theo số lượng.
        /// </summary>
        private static List<DashboardBreakdownItemDto> ToBreakdown(
            IEnumerable<(string Key, int Count)> rows)
        {
            var list = rows
                .GroupBy(r => r.Key)
                .Select(g => new DashboardBreakdownItemDto
                {
                    key = g.Key,
                    count = g.Sum(x => x.Count),
                })
                .OrderByDescending(x => x.count)
                .ToList();

            var total = list.Sum(x => x.count);

            if (total > 0)
            {
                foreach (var item in list)
                {
                    item.percent = Math.Round(item.count * 100m / total, 2);
                }
            }

            return list;
        }

        // =====================================================================
        // Tải máy
        // =====================================================================

        private async Task<List<DashboardMachineLoadDto>> BuildMachineLoadAsync(
            DateTime now,
            CancellationToken ct)
        {
            var machines = await _db.machines
                .AsNoTracking()
                .Where(m => m.is_active)
                .OrderBy(m => m.process_code)
                .ThenBy(m => m.machine_code)
                .Select(m => new
                {
                    m.machine_id,
                    m.machine_code,
                    m.process_code,
                    m.quantity,
                })
                .ToListAsync(ct);

            if (machines.Count == 0)
                return new List<DashboardMachineLoadDto>();

            // Đếm số công đoạn đang chạy trên mỗi machine_code.
            var busyRows = await _db.tasks
                .AsNoTracking()
                .Where(t => t.status != null
                            && TaskRunningStatuses.Contains(t.status)
                            && t.machine != null
                            && t.machine != "")
                .GroupBy(t => t.machine!)
                .Select(g => new { Machine = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            var busyMap = busyRows.ToDictionary(x => x.Machine, x => x.Count);

            return machines.Select(m =>
            {
                var capacity = Math.Max(1, m.quantity);
                var busy = busyMap.TryGetValue(m.machine_code, out var b) ? b : 0;

                // Không để busy vượt capacity: nhiều task có thể cùng trỏ 1 máy.
                busy = Math.Clamp(busy, 0, capacity);

                return new DashboardMachineLoadDto
                {
                    machine_id = m.machine_id,
                    machine_code = m.machine_code,
                    process_code = m.process_code,
                    capacity = capacity,
                    busy_now = busy,
                    free_now = capacity - busy,
                    utilization_percent = Math.Round(busy * 100m / capacity, 2),
                };
            }).ToList();
        }

        // =====================================================================
        // Vật tư dưới định mức
        // =====================================================================

        private async Task<List<DashboardLowStockItemDto>> BuildLowStockAsync(
            CancellationToken ct)
        {
            var rows = await _db.materials
                .AsNoTracking()
                .Where(m => m.min_stock != null
                            && m.min_stock > 0
                            && (m.stock_qty ?? 0) < m.min_stock)
                .OrderBy(m => (m.stock_qty ?? 0) - m.min_stock)
                .Take(DetailListLimit)
                .Select(m => new
                {
                    m.material_id,
                    m.code,
                    m.name,
                    m.unit,
                    StockQty = m.stock_qty ?? 0m,
                    MinStock = m.min_stock ?? 0m,
                })
                .ToListAsync(ct);

            return rows.Select(m => new DashboardLowStockItemDto
            {
                material_id = m.material_id,
                code = m.code,
                name = m.name,
                unit = m.unit,
                stock_qty = m.StockQty,
                min_stock = m.MinStock,
                shortage = Math.Max(0m, m.MinStock - m.StockQty),
                is_out_of_stock = m.StockQty <= 0,
            }).ToList();
        }

        // =====================================================================
        // Đơn sắp tới hạn giao
        // =====================================================================

        private async Task<List<DashboardUpcomingOrderDto>> BuildUpcomingDeliveriesAsync(
            DateTime today,
            CancellationToken ct)
        {
            var horizon = today.AddDays(UpcomingDeliveryDays);

            var rows = await _db.orders
                .AsNoTracking()
                .Where(o => o.delivery_date != null
                            && o.delivery_date <= horizon
                            && (o.status == null || !OrderClosedStatuses.Contains(o.status)))
                .OrderBy(o => o.delivery_date)
                .Take(DetailListLimit)
                .Select(o => new
                {
                    o.order_id,
                    o.code,
                    o.status,
                    o.payment_status,
                    o.delivery_date,
                    o.total_amount,
                })
                .ToListAsync(ct);

            return rows.Select(o =>
            {
                var deliveryDate = o.delivery_date!.Value.Date;
                var days = (deliveryDate - today).Days;

                return new DashboardUpcomingOrderDto
                {
                    order_id = o.order_id,
                    code = o.code,
                    status = o.status,
                    payment_status = o.payment_status,
                    delivery_date = o.delivery_date,
                    days_until_delivery = days,
                    total_amount = o.total_amount,
                    is_overdue = days < 0,
                };
            }).ToList();
        }

        // =====================================================================
        // Công đoạn quá hạn
        // =====================================================================

        private async Task<List<DashboardOverdueTaskDto>> BuildOverdueTasksAsync(
            DateTime now,
            CancellationToken ct)
        {
            var rows = await _db.tasks
                .AsNoTracking()
                .Where(t => t.status != null
                            && TaskRunningStatuses.Contains(t.status)
                            && t.planned_end_time != null
                            && t.planned_end_time < now)
                .OrderBy(t => t.planned_end_time)
                .Take(DetailListLimit)
                .Select(t => new
                {
                    t.task_id,
                    t.name,
                    t.status,
                    t.machine,
                    t.prod_id,
                    t.planned_end_time,
                    ProdCode = t.prod != null ? t.prod.code : null,
                })
                .ToListAsync(ct);

            return rows.Select(t => new DashboardOverdueTaskDto
            {
                task_id = t.task_id,
                name = t.name,
                status = t.status,
                machine = t.machine,
                prod_id = t.prod_id,
                prod_code = t.ProdCode,
                planned_end_time = t.planned_end_time,
                overdue_hours = t.planned_end_time.HasValue
                    ? (int)Math.Max(0, (now - t.planned_end_time.Value).TotalHours)
                    : 0,
            }).ToList();
        }

        // =====================================================================
        // Cảnh báo vận hành
        // =====================================================================

        /// <summary>
        /// Sinh cảnh báo từ chính số liệu vừa tính — không truy vấn thêm DB.
        /// Thứ tự: critical trước, sau đó warning, cuối cùng info.
        /// </summary>
        private static List<DashboardAlertDto> BuildAlerts(DashboardOverviewDto dto)
        {
            var alerts = new List<DashboardAlertDto>();
            var kpi = dto.kpi;

            if (kpi.materials_out_of_stock > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "critical",
                    code = "MATERIAL_OUT_OF_STOCK",
                    message = $"{kpi.materials_out_of_stock} vật tư đã hết hàng trong kho.",
                    count = kpi.materials_out_of_stock,
                });
            }

            if (kpi.orders_overdue > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "critical",
                    code = "ORDER_OVERDUE",
                    message = $"{kpi.orders_overdue} đơn hàng đã quá hạn giao.",
                    count = kpi.orders_overdue,
                });
            }

            if (kpi.tasks_overdue > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "warning",
                    code = "TASK_OVERDUE",
                    message = $"{kpi.tasks_overdue} công đoạn đang chạy quá thời gian kế hoạch.",
                    count = kpi.tasks_overdue,
                });
            }

            if (kpi.materials_low_stock > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "warning",
                    code = "MATERIAL_LOW_STOCK",
                    message = $"{kpi.materials_low_stock} vật tư dưới định mức tồn kho tối thiểu.",
                    count = kpi.materials_low_stock,
                });
            }

            if (kpi.pending_requests > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "info",
                    code = "REQUEST_PENDING",
                    message = $"{kpi.pending_requests} yêu cầu khách hàng đang chờ xử lý.",
                    count = kpi.pending_requests,
                });
            }

            if (kpi.waiting_quotes > 0)
            {
                alerts.Add(new DashboardAlertDto
                {
                    level = "info",
                    code = "QUOTE_WAITING",
                    message = $"{kpi.waiting_quotes} báo giá đang chờ khách phản hồi.",
                    count = kpi.waiting_quotes,
                });
            }

            return alerts;
        }
    }
}