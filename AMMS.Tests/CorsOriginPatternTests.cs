using System.Text.RegularExpressions;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Kiểm tra logic chuyển pattern CORS sang Regex trong Program.cs.
    ///
    /// Lỗi từng gặp: FE ở https://daiphuchaiamms.vercel.app gọi API và nhận
    /// "Failed to fetch" vì Cors:AllowedOrigins chỉ liệt kê daiphuchai.vercel.app.
    /// Vercel lại sinh URL preview mới mỗi lần deploy nên không thể liệt kê cứng.
    /// Các test dưới đây khoá lại hành vi của phần chuyển đổi pattern.
    /// </summary>
    public class CorsOriginPatternTests
    {
        /// <summary>
        /// Sao chép đúng công thức trong Program.cs để test không phụ thuộc
        /// vào việc dựng cả WebApplication.
        /// </summary>
        private static Regex ToRegex(string pattern) =>
            new Regex(
                "^" + Regex.Escape(pattern.Trim()).Replace("\\*", "[^.]*") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        [Theory]
        [InlineData("https://daiphuchaiamms-abc123.vercel.app")]
        [InlineData("https://daiphuchaiamms-git-main-truongpm234.vercel.app")]
        public void Pattern_MatchesVercelPreviewUrls(string origin)
        {
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.Matches(regex, origin);
        }

        [Fact]
        public void Pattern_MatchesPreviewWithSuffix()
        {
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.Matches(regex, "https://daiphuchaiamms-git-main-truongpm234.vercel.app");
            Assert.Matches(regex, "https://daiphuchaiamms-abc.vercel.app");
        }

        [Theory]
        [InlineData("https://evil.com")]
        [InlineData("https://daiphuchaiamms.vercel.app.evil.com")]
        [InlineData("https://notdaiphuchaiamms-abc.vercel.app")]
        [InlineData("http://daiphuchaiamms-abc.vercel.app")]
        public void Pattern_RejectsForeignOrigins(string origin)
        {
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.DoesNotMatch(regex, origin);
        }

        [Fact]
        public void Pattern_DoesNotCrossDotBoundary()
        {
            // [^.]* không được vượt qua dấu chấm, nếu không
            // "https://daiphuchaiamms-a.b.vercel.app" sẽ lọt qua.
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.DoesNotMatch(regex, "https://daiphuchaiamms-a.b.vercel.app");
        }

        [Fact]
        public void Pattern_IsCaseInsensitive()
        {
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.Matches(regex, "https://DAIPHUCHAIAMMS-ABC.vercel.app");
        }

        [Fact]
        public void Pattern_EscapesRegexSpecialCharacters()
        {
            // Dấu chấm trong domain phải là ký tự literal, không phải "any char".
            var regex = ToRegex("https://daiphuchaiamms-*.vercel.app");

            Assert.DoesNotMatch(regex, "https://daiphuchaiamms-abcXvercel.app");
        }
    }
}