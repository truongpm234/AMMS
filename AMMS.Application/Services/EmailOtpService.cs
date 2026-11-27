using AMMS.Application.Interfaces;
using Microsoft.Extensions.Logging;
using static AMMS.Shared.DTOs.Auth.Auth;

namespace AMMS.Application.Services
{
    /// <summary>
    /// Gửi và xác thực OTP qua email (dùng Resend).
    /// Field "phone" trong request được hiểu là địa chỉ email.
    /// </summary>
    public class EmailOtpService : ISmsOtpService
    {
        private readonly IEmailService _emailService;
        private readonly ILogger<EmailOtpService> _logger;

        public EmailOtpService(IEmailService emailService, ILogger<EmailOtpService> logger)
        {
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<SendOtpSmsResponse> SendOtpAsync(SendOtpSmsRequest req, CancellationToken ct = default)
        {
            var target = (req?.phone ?? "").Trim();

            if (string.IsNullOrWhiteSpace(target))
                return new SendOtpSmsResponse(false, "Thiếu email nhận OTP.");

            // Nếu là số điện thoại -> báo rõ đã chuyển sang email
            if (!LooksLikeEmail(target))
            {
                return new SendOtpSmsResponse(
                    false,
                    "Kênh SMS đã được thay bằng Email OTP. Vui lòng gửi email thay vì số điện thoại " +
                    "(hoặc dùng /api/Otps/send-otp).");
            }

            try
            {
                await _emailService.SendOtpAsync(target);
                return new SendOtpSmsResponse(true, "OTP đã được gửi tới email.");
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Gửi OTP email thất bại (tham số sai). email={Email}", target);
                return new SendOtpSmsResponse(false, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gửi OTP email thất bại. email={Email}", target);
                return new SendOtpSmsResponse(false, "Không gửi được OTP. Vui lòng thử lại sau.");
            }
        }

        public async Task<VerifyOtpSmsResponse> VerifyOtpAsync(VerifyOtpSmsRequest req, CancellationToken ct = default)
        {
            var target = (req?.phone ?? "").Trim();
            var code = (req?.otp ?? "").Trim();

            if (string.IsNullOrWhiteSpace(target))
                return new VerifyOtpSmsResponse(false, false, "Thiếu email xác thực OTP.");

            if (!LooksLikeEmail(target))
            {
                return new VerifyOtpSmsResponse(
                    false, false,
                    "Kênh SMS đã được thay bằng Email OTP. Vui lòng gửi email thay vì số điện thoại.");
            }

            if (string.IsNullOrWhiteSpace(code))
                return new VerifyOtpSmsResponse(false, false, "Thiếu mã OTP.");

            try
            {
                var ok = await _emailService.VerifyOtpAsync(target, code);

                return ok
                    ? new VerifyOtpSmsResponse(true, true, "OTP hợp lệ.")
                    : new VerifyOtpSmsResponse(true, false, "OTP không đúng hoặc đã hết hạn.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Xác thực OTP email thất bại. email={Email}", target);
                return new VerifyOtpSmsResponse(false, false, "Không xác thực được OTP. Vui lòng thử lại sau.");
            }
        }

        private static bool LooksLikeEmail(string value)
            => value.Contains('@') && value.Contains('.') && !value.StartsWith("@");
    }
}
