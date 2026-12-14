using AMMS.Infrastructure.Configurations;
using AMMS.Infrastructure.Interfaces;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;

namespace AMMS.Infrastructure.FileStorage
{
    public class CloudinaryFileStorageService : ICloudinaryFileStorageService
    {
        private readonly CloudinaryOptions _options;
        private readonly Lazy<Cloudinary> _cloudinary;
        private readonly string _cloudName;

        public CloudinaryFileStorageService(IOptions<CloudinaryOptions> options)
        {
            _options = options.Value ?? new CloudinaryOptions();
            _cloudName = _options.CloudName;

            /*
             * Lazy init: Cloudinary SDK throw ngay trong constructor nếu CloudName rỗng.
             * Nếu khởi tạo eager, mọi service inject ICloudinaryFileStorageService sẽ
             * KHÔNG resolve được (=> 500 toàn bộ API) chỉ vì thiếu config upload file.
             * Chỉ throw khi thực sự upload.
             */
            _cloudinary = new Lazy<Cloudinary>(() =>
            {
                if (string.IsNullOrWhiteSpace(_options.CloudName))
                    throw new InvalidOperationException(
                        "Cloudinary chưa được cấu hình. Vui lòng set Cloudinary:CloudName, Cloudinary:ApiKey, Cloudinary:ApiSecret.");

                /*
                 * Cloudinary cloud_name chỉ gồm chữ thường, số, '-' và '_' (ví dụ: df29qjtqo).
                 * Giá trị placeholder như "AMMS" (chữ hoa) sẽ bị Cloudinary trả về
                 * "Invalid cloud_name AMMS" — lỗi rất khó hiểu khi nhìn log.
                 * Kiểm tra sớm để báo rõ nguyên nhân: env var Cloudinary__CloudName
                 * chưa được set trên server (đang dùng giá trị mặc định trong appsettings.json).
                 */
                if (!IsValidCloudName(_options.CloudName))
                    throw new InvalidOperationException(
                        $"Cloudinary:CloudName = '{_options.CloudName}' không hợp lệ. " +
                        "Cloudinary cloud_name chỉ gồm chữ thường, số, '-' và '_' (ví dụ: df29qjtqo). " +
                        "Giá trị này thường là placeholder trong appsettings.json — hãy set biến môi trường " +
                        "Cloudinary__CloudName (cùng Cloudinary__ApiKey, Cloudinary__ApiSecret) trên server.");

                var account = new Account(
                    _options.CloudName,
                    _options.ApiKey,
                    _options.ApiSecret);

                return new Cloudinary(account);
            });
        }

        private static bool IsValidCloudName(string? cloudName)
        {
            if (string.IsNullOrWhiteSpace(cloudName))
                return false;

            foreach (var ch in cloudName)
            {
                var ok = (ch >= 'a' && ch <= 'z')
                         || (ch >= '0' && ch <= '9')
                         || ch == '-' || ch == '_';
                if (!ok) return false;
            }

            return true;
        }

        private Cloudinary Client => _cloudinary.Value;

        public async Task<string> UploadAsync(Stream fileStream, string fileName, string contentType, string folder)
        {
            if (!string.IsNullOrWhiteSpace(contentType) &&
                contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                var imageParams = new ImageUploadParams
                {
                    File = new FileDescription(fileName, fileStream),
                    Folder = folder,
                    UseFilename = true,
                    UniqueFilename = true,
                    Overwrite = false
                };

                var result = await Client.UploadAsync(imageParams);
                if (result.Error != null)
                    throw new Exception(result.Error.Message);

                return result.SecureUrl?.ToString() ?? throw new Exception("Upload image failed");
            }

            var rawParams = new RawUploadParams
            {
                File = new FileDescription(fileName, fileStream),
                Folder = folder,
                UseFilename = true,
                UniqueFilename = true,
                Overwrite = false
            };

            var rawResult = await Client.UploadAsync(rawParams);
            if (rawResult.Error != null)
                throw new Exception(rawResult.Error.Message);

            return rawResult.SecureUrl?.ToString() ?? throw new Exception("Upload raw failed");
        }

        public async Task<string> UploadRawWithPublicIdAsync(
            Stream fileStream,
            string fileName,
            string contentType,
            string publicId)
        {
            if (fileStream.CanSeek)
                fileStream.Position = 0;

            var rawParams = new RawUploadParams
            {
                File = new FileDescription(fileName, fileStream),
                PublicId = publicId,
                UseFilename = false,
                UniqueFilename = false,
                Overwrite = true
            };

            var result = await Client.UploadAsync(rawParams);
            if (result.Error != null)
                throw new Exception(result.Error.Message);

            return result.SecureUrl?.ToString() ?? throw new Exception("Upload raw failed");
        }

        public async Task<string> UploadImageWithPublicIdAsync(
            Stream fileStream,
            string fileName,
            string publicId)
        {
            if (fileStream.CanSeek)
                fileStream.Position = 0;

            var imageParams = new ImageUploadParams
            {
                File = new FileDescription(fileName, fileStream),
                PublicId = publicId,
                UseFilename = false,
                UniqueFilename = false,
                Overwrite = true
            };

            var result = await Client.UploadAsync(imageParams);
            if (result.Error != null)
                throw new Exception(result.Error.Message);

            return result.SecureUrl?.ToString() ?? throw new Exception("Upload image failed");
        }

        public string BuildImageUrl(string publicId, string format = "png")
        {
            format = string.IsNullOrWhiteSpace(format) ? "png" : format.Trim().ToLowerInvariant();
            return Client.Api.UrlImgUp.Secure(true).BuildUrl($"{publicId}.{format}");
        }
    }
}
