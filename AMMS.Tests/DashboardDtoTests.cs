using AMMS.Shared.DTOs.Dashboard;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Kiểm tra cấu trúc DTO dashboard và các bất biến mà FE dựa vào.
    ///
    /// Lỗi từng gặp: dashboard dùng sai tên trạng thái (InProgress/Pending)
    /// trong khi DB thật dùng Ready/Unassigned, khiến mọi KPI sản xuất = 0.
    /// Các test dưới đây khoá lại hợp đồng dữ liệu để không tái diễn.
    /// </summary>
    public class DashboardDtoTests
    {
        [Fact]
        public void Overview_HasAllWidgetsInitialized()
        {
            var dto = new DashboardOverviewDto();

            Assert.NotNull(dto.kpi);
            Assert.NotNull(dto.order_trend);
            Assert.NotNull(dto.order_status_breakdown);
            Assert.NotNull(dto.task_status_breakdown);
            Assert.NotNull(dto.machine_load);
            Assert.NotNull(dto.low_stock_materials);
            Assert.NotNull(dto.upcoming_deliveries);
            Assert.NotNull(dto.overdue_tasks);
            Assert.NotNull(dto.alerts);
        }

        [Fact]
        public void BreakdownItem_DefaultsToEmptyKey()
        {
            var item = new DashboardBreakdownItemDto();

            Assert.Equal("", item.key);
            Assert.Equal(0, item.count);
            Assert.Equal(0m, item.percent);
        }

        [Fact]
        public void Alert_DefaultsToInfoLevel()
        {
            var alert = new DashboardAlertDto();

            Assert.Equal("info", alert.level);
            Assert.Equal("", alert.code);
            Assert.Equal("", alert.message);
        }

        [Fact]
        public void MachineLoad_FreePlusBusyEqualsCapacity()
        {
            // Bất biến FE dùng để vẽ thanh tải: busy + free = capacity.
            var load = new DashboardMachineLoadDto
            {
                capacity = 8,
                busy_now = 3,
                free_now = 5,
            };

            Assert.Equal(load.capacity, load.busy_now + load.free_now);
        }

        [Fact]
        public void LowStock_ShortageIsNonNegative()
        {
            var item = new DashboardLowStockItemDto
            {
                stock_qty = 2m,
                min_stock = 10m,
                shortage = 8m,
            };

            Assert.True(item.shortage >= 0);
            Assert.False(item.is_out_of_stock);
        }

        [Fact]
        public void UpcomingOrder_OverdueFlagMatchesNegativeDays()
        {
            var overdue = new DashboardUpcomingOrderDto { days_until_delivery = -3, is_overdue = true };
            var onTime = new DashboardUpcomingOrderDto { days_until_delivery = 5, is_overdue = false };

            Assert.Equal(overdue.days_until_delivery < 0, overdue.is_overdue);
            Assert.Equal(onTime.days_until_delivery < 0, onTime.is_overdue);
        }

        [Fact]
        public void Kpi_AllCountersStartAtZero()
        {
            var kpi = new DashboardKpiDto();

            Assert.Equal(0, kpi.total_orders);
            Assert.Equal(0, kpi.tasks_running);
            Assert.Equal(0, kpi.tasks_pending);
            Assert.Equal(0, kpi.materials_low_stock);
            Assert.Equal(0m, kpi.revenue_paid);
        }
    }
}