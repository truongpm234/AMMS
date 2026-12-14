using AMMS.Infrastructure.Configurations;
using AMMS.Infrastructure.FileStorage;
using Microsoft.Extensions.Options;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Cloudinary cloud_name chỉ gồm chữ thường, số, '-' và '_'.
    /// Placeholder "AMMS" (chữ hoa) từng gây lỗi khó hiểu "Invalid cloud_name AMMS"
    /// khi env var Cloudinary__CloudName chưa được set trên server.
    /// Service phải báo lỗi rõ ràng ngay khi dùng, thay vì để Cloudinary trả lỗi mơ hồ.
    /// </summary>
    public class CloudinaryFileStorageServiceTests
    {
        private static CloudinaryFileStorageService CreateService(string cloudName)
        {
            var options = Options.Create(new CloudinaryOptions
            {
                CloudName = cloudName,
                ApiKey = "782454774117334",
                ApiSecret = "QzyR0cxK1qCxyrTD3AaQO5H0GwI"
            });

            return new CloudinaryFileStorageService(options);
        }

        [Theory]
        [InlineData("AMMS")]      // placeholder chữ hoa -> không hợp lệ
        [InlineData("My Cloud")]  // có khoảng trắng -> không hợp lệ
        [InlineData("cloud.name")] // có dấu chấm -> không hợp lệ
        public void InvalidCloudName_ThrowsWithHelpfulMessage(string cloudName)
        {
            var service = CreateService(cloudName);

            var ex = Assert.Throws<InvalidOperationException>(() => service.BuildImageUrl("abc"));

            Assert.Contains("Cloudinary:CloudName", ex.Message);
            Assert.Contains(cloudName, ex.Message);
        }

        [Fact]
        public void EmptyCloudName_ThrowsNotConfiguredMessage()
        {
            var service = CreateService("");

            var ex = Assert.Throws<InvalidOperationException>(() => service.BuildImageUrl("abc"));

            Assert.Contains("chưa được cấu hình", ex.Message);
        }

        [Theory]
        [InlineData("df29qjtqo")]
        [InlineData("my-cloud_1")]
        public void ValidCloudName_DoesNotThrow(string cloudName)
        {
            var service = CreateService(cloudName);

            var ex = Record.Exception(() => service.BuildImageUrl("abc"));

            Assert.Null(ex);
        }
    }
}
