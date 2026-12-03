using AMMS.Application.Interfaces;
using AMMS.Application.Services;
using Microsoft.Extensions.Configuration;
using Moq;
using System.IdentityModel.Tokens.Jwt;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// JWTService từng dùng int.Parse(_config["Jwt:ExpireMinutes"]) nên khi biến
    /// môi trường thiếu hoặc sai định dạng, mọi lần login đều ném
    /// ArgumentNullException/FormatException -> 500.
    /// </summary>
    public class JWTServiceTests
    {
        private static JWTService CreateService(Dictionary<string, string?> settings)
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();

            var userService = new Mock<IUserService>().Object;

            return new JWTService(config, userService);
        }

        private static Dictionary<string, string?> BaseSettings() => new()
        {
            ["Jwt:Key"] = "day-la-key-kiem-thu-toi-thieu-32-ky-tu!!",
            ["Jwt:Issuer"] = "AMMS.Tests",
            ["Jwt:Audience"] = "AMMS.Tests.Client",
        };

        [Fact]
        public void GenerateToken_DoesNotThrow_WhenExpireMinutesMissing()
        {
            var service = CreateService(BaseSettings());

            var ex = Record.Exception(() => service.GenerateToken(1, 2));

            Assert.Null(ex);
        }

        [Fact]
        public void GenerateToken_DoesNotThrow_WhenExpireMinutesNotANumber()
        {
            var settings = BaseSettings();
            settings["Jwt:ExpireMinutes"] = "khong-phai-so";

            var service = CreateService(settings);

            var ex = Record.Exception(() => service.GenerateToken(1, 2));

            Assert.Null(ex);
        }

        [Fact]
        public void GenerateToken_UsesConfiguredExpireMinutes()
        {
            var settings = BaseSettings();
            settings["Jwt:ExpireMinutes"] = "90";

            var service = CreateService(settings);

            var before = DateTime.UtcNow;
            var token = service.GenerateToken(1, 2);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            // ValidFrom mặc định là MinValue vì token không set notBefore,
            // nên phải so với thời điểm phát hành.
            var lifetime = (jwt.ValidTo - before).TotalMinutes;

            Assert.InRange(lifetime, 89, 91);
        }

        [Fact]
        public void GenerateToken_FallsBackToDefault_WhenExpireMinutesIsZeroOrNegative()
        {
            var settings = BaseSettings();
            settings["Jwt:ExpireMinutes"] = "0";

            var service = CreateService(settings);

            var before = DateTime.UtcNow;
            var token = service.GenerateToken(1, 2);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            var lifetime = (jwt.ValidTo - before).TotalMinutes;

            // Mặc định 60 phút; token hết hạn ngay lập tức sẽ vô dụng.
            Assert.InRange(lifetime, 59, 61);
        }

        [Fact]
        public void GenerateToken_ThrowsClearError_WhenKeyMissing()
        {
            var settings = BaseSettings();
            settings.Remove("Jwt:Key");

            var service = CreateService(settings);

            var ex = Assert.Throws<InvalidOperationException>(
                () => service.GenerateToken(1, 2));

            Assert.Contains("Jwt:Key", ex.Message);
        }

        [Fact]
        public void GenerateToken_EmitsRoleIdClaim()
        {
            var service = CreateService(BaseSettings());

            var token = service.GenerateToken(7, 3);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            Assert.Equal("7", jwt.Claims.First(c => c.Type == "user_id").Value);
            Assert.Equal("3", jwt.Claims.First(c => c.Type == "roleid").Value);
        }

        [Fact]
        public void GenerateToken_UsesZeroRoleId_WhenRoleIdMissing()
        {
            var service = CreateService(BaseSettings());

            var token = service.GenerateToken(7, null);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            Assert.Equal("0", jwt.Claims.First(c => c.Type == "roleid").Value);
        }
    }
}