using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AMMS.Shared.Helpers
{
    public static class AppTime
    {
        /*
         * Timezone ID khác nhau giữa Windows và Linux:
         *   Windows : "SE Asia Standard Time"
         *   Linux   : "Asia/Ho_Chi_Minh"  (container aspnet:8.0 chạy Debian)
         *
         * Chỉ dùng một ID sẽ ném TimeZoneNotFoundException ở nền tảng còn lại,
         * làm sập mọi chỗ gọi AppTime (gần 90 chỗ). Thử lần lượt cả hai.
         */
        private static readonly TimeZoneInfo VnTz = ResolveVnTimeZone();

        private static TimeZoneInfo ResolveVnTimeZone()
        {
            foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                    // thử ID tiếp theo
                }
                catch (InvalidTimeZoneException)
                {
                    // dữ liệu timezone hỏng, thử ID tiếp theo
                }
            }

            // Không tìm được timezone VN: dùng giờ UTC để app vẫn chạy,
            // sai lệch 7 giờ còn hơn ném exception ở mọi request.
            return TimeZoneInfo.Utc;
        }

        public static DateTime NowVn()
            => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VnTz);

        public static DateTime NowVnUnspecified()
            => DateTime.SpecifyKind(NowVn(), DateTimeKind.Unspecified);

        public static DateTime? NormalizeToVnDateOnlyUnspecified(DateTime? input)
        {
            if (!input.HasValue) return null;

            var dt = input.Value;
            DateTime vnTime;

            if (dt.Kind == DateTimeKind.Utc)
            {
                vnTime = TimeZoneInfo.ConvertTimeFromUtc(dt, VnTz);
            }
            else if (dt.Kind == DateTimeKind.Local)
            {
                vnTime = TimeZoneInfo.ConvertTime(dt, VnTz);
            }
            else
            {
                vnTime = dt;
            }

            return new DateTime(vnTime.Year, vnTime.Month, vnTime.Day, 0, 0, 0, DateTimeKind.Unspecified);
        }
    }
}
