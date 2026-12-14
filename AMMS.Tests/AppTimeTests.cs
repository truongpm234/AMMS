using AMMS.Shared.Helpers;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// AppTime phải chạy được trên cả Windows và Linux.
    ///
    /// Lỗi cũ: chỉ dùng "SE Asia Standard Time" (ID của Windows) nên trên
    /// container Linux (aspnet:8.0) sẽ ném TimeZoneNotFoundException, làm sập
    /// mọi endpoint có gọi AppTime — trong đó có /api/Machine/availability-snapshot.
    /// </summary>
    public class AppTimeTests
    {
        [Fact]
        public void NowVn_DoesNotThrow_OnAnyPlatform()
        {
            var ex = Record.Exception(() => AppTime.NowVn());
            Assert.Null(ex);
        }

        [Fact]
        public void NowVnUnspecified_ReturnsUnspecifiedKind()
        {
            var value = AppTime.NowVnUnspecified();

            Assert.Equal(DateTimeKind.Unspecified, value.Kind);
        }

        [Fact]
        public void NowVnUnspecified_IsCloseToUtcPlus7()
        {
            // Cho phép lệch 2 phút để tránh flaky test.
            var expected = DateTime.UtcNow.AddHours(7);
            var actual = AppTime.NowVnUnspecified();

            var drift = (actual - expected).Duration();

            Assert.True(
                drift < TimeSpan.FromMinutes(2),
                $"AppTime lệch {drift.TotalMinutes:F1} phút so với UTC+7. " +
                "Nhiều khả năng timezone VN không resolve được và đang fallback UTC.");
        }

        [Fact]
        public void NowVnAsUtc_ReturnsUtcKind()
        {
            // Cột notifications.time là timestamptz: Npgsql 8 chỉ chấp nhận Kind=Utc.
            var value = AppTime.NowVnAsUtc();

            Assert.Equal(DateTimeKind.Utc, value.Kind);
        }

        [Fact]
        public void NowVnAsUtc_KeepsVnWallClock()
        {
            // Giá trị phải giữ giờ VN (UTC+7) để hiển thị không lệch 7 giờ,
            // chỉ khác NowVnUnspecified ở Kind.
            var expected = DateTime.UtcNow.AddHours(7);
            var actual = AppTime.NowVnAsUtc();

            var drift = (actual - expected).Duration();

            Assert.True(
                drift < TimeSpan.FromMinutes(2),
                $"AppTime.NowVnAsUtc lệch {drift.TotalMinutes:F1} phút so với UTC+7.");
        }

        [Fact]
        public void NormalizeToVnDateOnlyUnspecified_KeepsDateAndDropsTime()
        {
            var input = new DateTime(2026, 12, 2, 15, 45, 30, DateTimeKind.Unspecified);

            var result = AppTime.NormalizeToVnDateOnlyUnspecified(input);

            Assert.NotNull(result);
            Assert.Equal(new DateTime(2026, 12, 2), result!.Value);
            Assert.Equal(DateTimeKind.Unspecified, result.Value.Kind);
        }

        [Fact]
        public void NormalizeToVnDateOnlyUnspecified_ReturnsNullForNull()
        {
            Assert.Null(AppTime.NormalizeToVnDateOnlyUnspecified(null));
        }
    }
}
