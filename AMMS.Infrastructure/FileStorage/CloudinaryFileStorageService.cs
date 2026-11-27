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

                var account = new Account(
                    _options.CloudName,
                    _options.ApiKey,
                    _options.ApiSecret);

                return new Cloudinary(account);
            });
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
