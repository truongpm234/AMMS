using AMMS.Infrastructure.Interfaces;

namespace AMMS.Application.Helpers
{
    /// <summary>
    /// Lịch làm việc dùng cho lập lịch sản xuất.
    ///
    /// - Giờ hành chính + giờ nghỉ trưa đọc từ estimate_config (config_group = "planning").
    /// - Ngày nghỉ (lễ / chủ nhật / override trong production_calendar) được nạp 1 LẦN cho cả
    ///   khoảng ngày rồi cache trong bộ nhớ, tránh 1 roundtrip DB cho mỗi lần kiểm tra 1 ngày
    ///   (scheduler gọi IsWorkingDay rất nhiều lần).
    /// - Hỗ trợ work_on_sunday để đổi quy tắc nghỉ cuối tuần.
    /// - Có PrimeAsync để nạp trước khoảng ngày cần lập lịch.
    /// </summary>
    public class WorkCalendar
    {
        private readonly IProductionExecutionRepository _repo;
        private WorkCalendarConfig? _config;

        // Cache ngày nghỉ theo ngày (key = Date).
        // Vòng đời = 1 instance = 1 HTTP request (service được đăng ký Scoped).
        // Cố ý KHÔNG dùng singleton: lịch (ngày lễ) có thể bị admin sửa bất cứ lúc nào,
        // cache lâu sẽ khiến lập lịch rơi vào ngày nghỉ. Trong 1 request, PrimeAsync nạp
        // 1 query duy nhất rồi dùng lại cho toàn bộ quá trình planning.
        private readonly Dictionary<DateTime, bool> _nonWorkingDayCache = new();
        private bool _workOnSunday;
        private bool _configLoaded;

        private static readonly TimeSpan MaxLookahead = TimeSpan.FromDays(730);

        public WorkCalendar(IProductionExecutionRepository repo)
        {
            _repo = repo;
        }

        /// <summary>
        /// Nạp trước lịch cho khoảng ngày cần lập kế hoạch (1 query duy nhất).
        /// Gọi trước khi build plan để quá trình planning không phát sinh truy vấn lịch.
        /// </summary>
        public async Task PrimeAsync(DateTime fromDate, DateTime toDate, CancellationToken ct = default)
        {
            EnsureConfig();

            var from = fromDate.Date;
            var to = toDate.Date;
            if (to < from)
                return;

            if ((to - from) > MaxLookahead)
                to = from.Add(MaxLookahead);

            var rows = await _repo.GetCalendarRangeAsync(from, to, ct);

            foreach (var r in rows)
                _nonWorkingDayCache[r.calendar_date.Date] = r.is_non_working_day;

            for (var d = from; d <= to; d = d.AddDays(1))
            {
                if (!_nonWorkingDayCache.ContainsKey(d))
                    _nonWorkingDayCache[d] = IsDefaultNonWorking(d);
            }
        }

        /// <summary>Xóa cache (dùng khi cấu hình lịch thay đổi trong cùng vòng đời service).</summary>
        public void InvalidateCache()
        {
            _nonWorkingDayCache.Clear();
            _config = null;
            _configLoaded = false;
        }

        public DateTime NormalizeStart(DateTime input)
        {
            var cfg = GetConfig();
            var current = DateTime.SpecifyKind(input, DateTimeKind.Unspecified);

            for (var guard = 0; guard < 4000; guard++)
            {
                current = NormalizeToWorkingTime(current, cfg);

                if (IsWorkingDay(current.Date))
                    return current;

                current = current.Date.AddDays(1).Add(cfg.WorkStart);
            }

            throw new InvalidOperationException(
                $"Không tìm được ngày làm việc bắt đầu từ {input:yyyy-MM-dd HH:mm}. " +
                "Kiểm tra cấu hình lịch (work_on_sunday / production_calendar).");
        }

        public DateTime AddWorkingHours(DateTime start, double hours)
        {
            if (hours <= 0)
                return NormalizeStart(start);

            var cfg = GetConfig();
            var current = NormalizeStart(start);
            var remainingMinutes = (int)Math.Ceiling(hours * 60d);

            for (var guard = 0; guard < 20000 && remainingMinutes > 0; guard++)
            {
                current = NormalizeStart(current);

                var segmentEnd = GetSegmentEnd(current, cfg);
                var availableMinutes = (int)(segmentEnd - current).TotalMinutes;

                if (availableMinutes <= 0)
                {
                    current = MoveToNextSegment(current, cfg);
                    continue;
                }

                if (remainingMinutes <= availableMinutes)
                    return current.AddMinutes(remainingMinutes);

                remainingMinutes -= availableMinutes;
                current = MoveToNextSegment(segmentEnd, cfg);
            }

            return current;
        }

        /// <summary>
        /// Tổng số giờ làm việc thực tế trong [from, to] (đã trừ nghỉ trưa và ngày nghỉ).
        /// Dùng để kiểm tra năng lực còn lại so với deadline.
        /// </summary>
        public double WorkingHoursBetween(DateTime from, DateTime to)
        {
            if (to <= from)
                return 0;

            var cfg = GetConfig();
            var cursor = NormalizeStart(from);
            double total = 0;

            for (var guard = 0; guard < 20000 && cursor < to; guard++)
            {
                cursor = NormalizeStart(cursor);
                if (cursor >= to)
                    break;

                var segmentEnd = GetSegmentEnd(cursor, cfg);
                var sliceEnd = segmentEnd < to ? segmentEnd : to;

                if (sliceEnd > cursor)
                    total += (sliceEnd - cursor).TotalHours;

                cursor = MoveToNextSegment(segmentEnd, cfg);
            }

            return total;
        }

        private WorkCalendarConfig GetConfig()
        {
            EnsureConfig();
            return _config!;
        }

        private void EnsureConfig()
        {
            if (_configLoaded && _config != null)
                return;

            var rows = _repo.GetPlanningConfigs();

            string? Get(string key) => rows.FirstOrDefault(x => x.config_key == key)?.value_text;

            var cfg = new WorkCalendarConfig
            {
                WorkStart = ParseTime(Get("work_start_time"), new TimeSpan(8, 0, 0)),
                BreakStart = ParseTime(Get("break_start_time"), new TimeSpan(12, 0, 0)),
                BreakEnd = ParseTime(Get("break_end_time"), new TimeSpan(13, 0, 0)),
                WorkEnd = ParseTime(Get("work_end_time"), new TimeSpan(17, 0, 0))
            };

            // Tự sửa config lỗi để tránh vỡ scheduler
            if (cfg.WorkEnd <= cfg.WorkStart)
                cfg.WorkEnd = cfg.WorkStart.Add(TimeSpan.FromHours(8));

            if (cfg.BreakStart < cfg.WorkStart || cfg.BreakStart > cfg.WorkEnd)
                cfg.BreakStart = cfg.WorkEnd;

            if (cfg.BreakEnd < cfg.BreakStart || cfg.BreakEnd > cfg.WorkEnd)
                cfg.BreakEnd = cfg.BreakStart;

            _workOnSunday = ParseBool(Get("work_on_sunday"), false);
            _config = cfg;
            _configLoaded = true;
        }

        private static DateTime NormalizeToWorkingTime(DateTime dt, WorkCalendarConfig cfg)
        {
            var t = dt.TimeOfDay;

            if (t < cfg.WorkStart)
                return dt.Date.Add(cfg.WorkStart);

            if (t >= cfg.WorkEnd)
                return dt.Date.AddDays(1).Add(cfg.WorkStart);

            var hasBreak = cfg.BreakEnd > cfg.BreakStart;
            if (hasBreak && t >= cfg.BreakStart && t < cfg.BreakEnd)
                return dt.Date.Add(cfg.BreakEnd);

            return dt;
        }

        private bool IsWorkingDay(DateTime date)
        {
            var d = date.Date;

            // Đã cache (từ PrimeAsync hoặc từ lần kiểm tra trước) -> không chạm DB
            if (_nonWorkingDayCache.TryGetValue(d, out var isNonWorking))
                return !isNonWorking;

            // Chưa cache: nạp đúng 1 ngày này rồi lưu lại cho các lần sau
            var row = _repo.GetCalendarByDate(d);
            var nonWorking = row != null ? row.is_non_working_day : IsDefaultNonWorking(d);

            _nonWorkingDayCache[d] = nonWorking;
            return !nonWorking;
        }

        private bool IsDefaultNonWorking(DateTime date)
        {
            // Chủ nhật nghỉ theo mặc định, trừ khi config bật work_on_sunday
            return date.DayOfWeek == DayOfWeek.Sunday && !_workOnSunday;
        }

        private static DateTime GetSegmentEnd(DateTime dt, WorkCalendarConfig cfg)
        {
            var t = dt.TimeOfDay;
            var hasBreak = cfg.BreakEnd > cfg.BreakStart;

            // Buổi sáng: trước giờ nghỉ trưa -> kết thúc phân đoạn là BreakStart
            if (hasBreak && t < cfg.BreakStart)
                return dt.Date.Add(cfg.BreakStart);

            // Buổi chiều: đã qua giờ nghỉ (hoặc không có nghỉ) và còn trong giờ làm
            if ((!hasBreak || t >= cfg.BreakEnd) && t < cfg.WorkEnd)
                return dt.Date.Add(cfg.WorkEnd);

            return dt;
        }

        /// <summary>
        /// Nhảy sang phân đoạn làm việc kế tiếp.
        /// dt thường là ĐIỂM KẾT THÚC của phân đoạn hiện tại (ví dụ 12:00 = BreakStart,
        /// hoặc 17:00 = WorkEnd).
        /// - Nếu t == BreakStart  -> nhảy sang BreakEnd (nghỉ trưa xong làm tiếp).
        /// - Nếu t >= WorkEnd     -> sang ngày hôm sau, đầu ca.
        /// - Các trường hợp khác  -> sang ngày hôm sau, đầu ca (an toàn).
        /// </summary>
        private static DateTime MoveToNextSegment(DateTime dt, WorkCalendarConfig cfg)
        {
            var t = dt.TimeOfDay;
            var hasBreak = cfg.BreakEnd > cfg.BreakStart;

            // Dùng >= để bắt đúng trường hợp t == BreakStart (nghỉ trưa xong làm tiếp).
            if (hasBreak && t >= cfg.BreakStart && t < cfg.BreakEnd)
                return dt.Date.Add(cfg.BreakEnd);

            return dt.Date.AddDays(1).Add(cfg.WorkStart);
        }

        private static TimeSpan ParseTime(string? raw, TimeSpan fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            if (TimeSpan.TryParse(raw, out var ts))
                return ts;

            return fallback;
        }

        private static bool ParseBool(string? raw, bool fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            var v = raw.Trim().ToLowerInvariant();

            if (v is "1" or "true" or "yes" or "y")
                return true;

            if (v is "0" or "false" or "no" or "n")
                return false;

            return fallback;
        }

        private sealed class WorkCalendarConfig
        {
            public TimeSpan WorkStart { get; set; }
            public TimeSpan BreakStart { get; set; }
            public TimeSpan BreakEnd { get; set; }
            public TimeSpan WorkEnd { get; set; }
        }
    }
}