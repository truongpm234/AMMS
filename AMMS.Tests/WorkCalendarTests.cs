using AMMS.Application.Helpers;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using Moq;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Test lịch làm việc (WorkCalendar): giờ hành chính, nghỉ trưa, ngày lễ, chủ nhật.
    /// Dùng Moq nên không cần implement 255 method của interface.
    /// </summary>
    public class WorkCalendarTests
    {
        private static (WorkCalendar Cal, Mock<IProductionExecutionRepository> Repo) Build(
            string workStart = "08:00",
            string breakStart = "12:00",
            string breakEnd = "13:00",
            string workEnd = "17:00",
            string? workOnSunday = null,
            Dictionary<DateTime, bool>? holidays = null)
        {
            var configs = new List<estimate_config>
            {
                new() { config_group = "planning", config_key = "work_start_time", value_text = workStart, updated_at = DateTime.UtcNow },
                new() { config_group = "planning", config_key = "break_start_time", value_text = breakStart, updated_at = DateTime.UtcNow },
                new() { config_group = "planning", config_key = "break_end_time", value_text = breakEnd, updated_at = DateTime.UtcNow },
                new() { config_group = "planning", config_key = "work_end_time", value_text = workEnd, updated_at = DateTime.UtcNow }
            };

            if (workOnSunday != null)
            {
                configs.Add(new estimate_config
                {
                    config_group = "planning",
                    config_key = "work_on_sunday",
                    value_text = workOnSunday,
                    updated_at = DateTime.UtcNow
                });
            }

            var holidayMap = holidays ?? new Dictionary<DateTime, bool>();

            var repo = new Mock<IProductionExecutionRepository>(MockBehavior.Loose);
            repo.Setup(x => x.GetPlanningConfigs()).Returns(configs);
            repo.Setup(x => x.GetPlanningConfigsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(configs);

            repo.Setup(x => x.GetCalendarByDate(It.IsAny<DateTime>()))
                .Returns<DateTime>(d => holidayMap.TryGetValue(d.Date, out var nonWorking)
                    ? new production_calendar { calendar_date = d.Date, is_non_working_day = nonWorking, holiday_type = "LE" }
                    : null);

            repo.Setup(x => x.GetCalendarRangeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((DateTime from, DateTime to, CancellationToken _) =>
                    holidayMap
                        .Where(kv => kv.Key >= from.Date && kv.Key <= to.Date)
                        .Select(kv => new production_calendar { calendar_date = kv.Key, is_non_working_day = kv.Value, holiday_type = "LE" })
                        .ToList());

            return (new WorkCalendar(repo.Object), repo);
        }

        // 2026-06-08 là THỨ HAI (ngày làm việc)
        private static readonly DateTime Monday = new(2026, 6, 8);

        [Fact]
        public void NormalizeStart_TruocGioLam_VeDungGioBatDau()
        {
            var (cal, _) = Build();
            Assert.Equal(Monday.AddHours(8), cal.NormalizeStart(Monday.AddHours(6)));
        }

        [Fact]
        public void NormalizeStart_TrongGioNghiTrua_NhaySangSauNghi()
        {
            var (cal, _) = Build();
            Assert.Equal(Monday.AddHours(13), cal.NormalizeStart(Monday.AddHours(12).AddMinutes(30)));
        }

        [Fact]
        public void NormalizeStart_SauGioLam_SangNgayHomSau()
        {
            var (cal, _) = Build();
            Assert.Equal(Monday.AddDays(1).AddHours(8), cal.NormalizeStart(Monday.AddHours(18)));
        }

        [Fact]
        public void NormalizeStart_ChuNhat_NhaySangThuHai()
        {
            var (cal, _) = Build();
            var sunday = Monday.AddDays(-1);
            Assert.Equal(Monday.AddHours(8), cal.NormalizeStart(sunday.AddHours(9)));
        }

        [Fact]
        public void NormalizeStart_ChuNhat_NhungBatWorkOnSunday_VanLam()
        {
            var (cal, _) = Build(workOnSunday: "true");
            var sunday = Monday.AddDays(-1);
            Assert.Equal(sunday.AddHours(9), cal.NormalizeStart(sunday.AddHours(9)));
        }

        [Fact]
        public void NormalizeStart_NgayLeTrongDb_NhaySangNgayKeTiep()
        {
            var tuesday = Monday.AddDays(1);
            var (cal, _) = Build(holidays: new Dictionary<DateTime, bool> { [tuesday] = true });

            Assert.Equal(Monday.AddDays(2).AddHours(8), cal.NormalizeStart(tuesday.AddHours(9)));
        }

        [Fact]
        public void AddWorkingHours_2Gio_TrongCungCa()
        {
            var (cal, _) = Build();
            Assert.Equal(Monday.AddHours(11), cal.AddWorkingHours(Monday.AddHours(9), 2));
        }

        [Fact]
        public void AddWorkingHours_QuaNghiTrua_KhongTinhGioNghi()
        {
            var (cal, _) = Build();
            // 11:00 + 2h: 11-12 (1h), nghi 12-13, con 1h => 13:00-14:00
            Assert.Equal(Monday.AddHours(14), cal.AddWorkingHours(Monday.AddHours(11), 2));
        }

        [Fact]
        public void AddWorkingHours_QuaNgayHomSau_PhaiNhay()
        {
            var (cal, _) = Build();
            // 16:00 + 4h: 16-17 (1h), hom sau 8:00 + 3h = 11:00
            Assert.Equal(Monday.AddDays(1).AddHours(11), cal.AddWorkingHours(Monday.AddHours(16), 4));
        }

        [Fact]
        public void AddWorkingHours_Zero_VeDauCa()
        {
            var (cal, _) = Build();
            Assert.Equal(Monday.AddHours(10), cal.AddWorkingHours(Monday.AddHours(10), 0));
        }

        [Fact]
        public void WorkingHoursBetween_MotNgayDayDu_TruNghiTrua()
        {
            var (cal, _) = Build();
            // 08:00 -> 17:00 = 9h - 1h nghi = 8h
            Assert.Equal(8, cal.WorkingHoursBetween(Monday.AddHours(8), Monday.AddHours(17)), 2);
        }

        [Fact]
        public void PrimeAsync_NapTruocLich_KhongGoiDbLai()
        {
            var tuesday = Monday.AddDays(1);
            var (cal, repo) = Build(holidays: new Dictionary<DateTime, bool> { [tuesday] = true });

            cal.PrimeAsync(Monday, Monday.AddDays(7)).GetAwaiter().GetResult();

            Assert.Equal(Monday.AddDays(2).AddHours(8), cal.NormalizeStart(tuesday.AddHours(9)));
            repo.Verify(x => x.GetCalendarByDate(It.IsAny<DateTime>()), Times.Never);
        }
    }
}
