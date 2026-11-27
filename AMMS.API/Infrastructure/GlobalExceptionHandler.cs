using AMMS.Shared.DTOs.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AMMS.API.Infrastructure
{
    /// <summary>
    /// Xử lý exception toàn cục, trả về ProblemDetails chuẩn (RFC 7807).
    /// Mục tiêu:
    /// - Không để stack trace / message kỹ thuật lọt ra client.
    /// - Trả về mã lỗi ổn định (error_code) để FE xử lý.
    /// - Log đầy đủ ở server để truy vết.
    /// </summary>
    public sealed class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            var (status, code, message) = Map(exception);

            // Lỗi 5xx là lỗi hệ thống -> log Error kèm stack trace
            if (status >= 500)
            {
                _logger.LogError(
                    exception,
                    "Unhandled exception. Path={Path}, Method={Method}",
                    httpContext.Request.Path,
                    httpContext.Request.Method);
            }
            else
            {
                _logger.LogWarning(
                    "Handled exception {Code}. Path={Path}, Message={Message}",
                    code,
                    httpContext.Request.Path,
                    exception.Message);
            }

            var problem = new ProblemDetails
            {
                Status = status,
                Title = code,
                Detail = message,
                Instance = httpContext.Request.Path
            };

            problem.Extensions["error_code"] = code;
            problem.Extensions["trace_id"] = httpContext.TraceIdentifier;

            httpContext.Response.StatusCode = status;
            httpContext.Response.ContentType = "application/problem+json";

            try
            {
                await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            }
            catch (Exception writeEx)
            {
                _logger.LogError(writeEx, "Failed to write ProblemDetails response");
            }

            return true;
        }

        private static (int Status, string Code, string Message) Map(Exception ex)
        {
            return ex switch
            {
                // BomValidationException kế thừa InvalidOperationException nên phải đứng trước.
                // BOM thiếu vật tư -> trả chi tiết để FE hiển thị danh sách thiếu.
                BomValidationException bom
                    => (StatusCodes.Status422UnprocessableEntity, "BOM_MISSING_MATERIAL",
                        $"BOM thiếu {bom.Items.Count} dòng vật tư chưa map."),

                // Lỗi nghiệp vụ do lập trình viên chủ động ném -> 400
                ArgumentException or ArgumentNullException
                    => (StatusCodes.Status400BadRequest, "INVALID_ARGUMENT", ex.Message),

                InvalidOperationException
                    => (StatusCodes.Status400BadRequest, "INVALID_OPERATION", ex.Message),

                UnauthorizedAccessException
                    => (StatusCodes.Status403Forbidden, "FORBIDDEN", "Bạn không có quyền thực hiện thao tác này."),

                KeyNotFoundException
                    => (StatusCodes.Status404NotFound, "NOT_FOUND", ex.Message),

                // Thanh toán
                PayOsException
                    => (StatusCodes.Status502BadGateway, "PAYMENT_GATEWAY_ERROR", ex.Message),

                // Hết thời gian / huỷ (499 là client closed request, không có hằng số trong StatusCodes)
                OperationCanceledException or TaskCanceledException
                    => (499, "REQUEST_CANCELLED", "Yêu cầu đã bị huỷ."),

                // Mặc định: lỗi hệ thống, không lộ chi tiết
                _ => (StatusCodes.Status500InternalServerError, "INTERNAL_ERROR",
                      "Đã xảy ra lỗi hệ thống. Vui lòng thử lại hoặc liên hệ quản trị viên.")
            };
        }
    }
}
