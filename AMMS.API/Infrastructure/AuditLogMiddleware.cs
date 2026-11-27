using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using System.Diagnostics;
using System.Security.Claims;
using System.Text;

namespace AMMS.API.Infrastructure
{
    /// <summary>
    /// Middleware ghi nhật ký tự động cho các request ghi dữ liệu (POST/PUT/PATCH/DELETE).
    ///
    /// Nguyên tắc:
    /// - Chỉ ghi khi request thành công (2xx) để tránh nhiễu log bởi request lỗi.
    /// - Với PUT/PATCH: đọc lại body gửi lên (new_value).
    /// - Với DELETE: ghi lại path + query (entity_id).
    /// - KHÔNG chặn request: mọi lỗi ghi audit đều bị nuốt và log riêng.
    /// - Bỏ qua các endpoint không cần audit: /login, /hubs, /health, /hangfire.
    /// </summary>
    public sealed class AuditLogMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<AuditLogMiddleware> _logger;

        // Endpoint không ghi audit (quá nhiều nhiễu hoặc không phải thao tác dữ liệu)
        private static readonly string[] SkipPaths =
        {
            "/health", "/internal/ping", "/hubs", "/hangfire", "/swagger"
        };

        private const int MaxBodyLength = 4000;

        /// <summary>
        /// Field nhạy cảm KHÔNG được ghi vào audit log.
        /// So khớp không phân biệt hoa thường trên tên property JSON.
        /// </summary>
        private static readonly string[] SensitiveFields =
        {
            "password", "oldpassword", "newpassword", "confirmpassword",
            "token", "accesstoken", "refreshtoken", "otp",
            "secret", "apikey", "checksumkey", "apisecret"
        };

        public AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, IAuditLogRepository auditRepo)
        {
            var method = context.Request.Method?.ToUpperInvariant() ?? "";

            var isWrite = method is "POST" or "PUT" or "PATCH" or "DELETE";
            var path = context.Request.Path.Value ?? "";

            if (!isWrite || SkipPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                await _next(context);
                return;
            }

            // Chỉ đọc body khi có thể (tránh ảnh hưởng upload file lớn)
            string? requestBody = null;
            if (method is "PUT" or "PATCH" or "POST"
                && context.Request.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true)
            {
                requestBody = await ReadBodySafelyAsync(context);
            }

            var sw = Stopwatch.StartNew();
            await _next(context);
            sw.Stop();

            // Chỉ ghi khi thành công
            if (context.Response.StatusCode < 200 || context.Response.StatusCode >= 300)
                return;

            try
            {
                var entry = BuildEntry(context, method, path, requestBody);
                if (entry == null)
                    return;

                await auditRepo.WriteAsync(entry, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AuditLogMiddleware failed. Path={Path}", path);
            }
        }

        private static async Task<string?> ReadBodySafelyAsync(HttpContext context)
        {
            try
            {
                context.Request.EnableBuffering();

                using var reader = new StreamReader(
                    context.Request.Body,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: false,
                    leaveOpen: true);

                var body = await reader.ReadToEndAsync();
                context.Request.Body.Position = 0;

                if (string.IsNullOrWhiteSpace(body))
                    return null;

                // Xoá các field nhạy cảm (password, token, otp...) trước khi lưu
                body = MaskSensitiveFields(body);

                return body.Length > MaxBodyLength
                    ? body.Substring(0, MaxBodyLength) + "...(truncated)"
                    : body;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Thay giá trị các field nhạy cảm bằng "***" trong chuỗi JSON.
        /// Không parse JSON đầy đủ để tránh phụ thuộc cấu trúc; dùng regex an toàn.
        /// </summary>
        internal static string MaskSensitiveFields(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return json;

            var result = json;

            foreach (var field in SensitiveFields)
            {
                // "password": "abc"  ->  "password": "***"
                result = System.Text.RegularExpressions.Regex.Replace(
                    result,
                    $"(\"{System.Text.RegularExpressions.Regex.Escape(field)}\"\\s*:\\s*)\"[^\"]*\"",
                    "$1\"***\"",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }

            return result;
        }

        private static audit_log? BuildEntry(
            HttpContext context,
            string method,
            string path,
            string? requestBody)
        {
            var user = context.User;

            int? userId = null;
            var rawUserId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(rawUserId, out var parsed))
                userId = parsed;

            var action = method switch
            {
                "POST" => "CREATE",
                "PUT" => "UPDATE",
                "PATCH" => "UPDATE",
                "DELETE" => "DELETE",
                _ => method
            };

            // entity lấy từ segment đầu tiên sau /api/
            var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            var entity = segments.Length >= 2 && string.Equals(segments[0], "api", StringComparison.OrdinalIgnoreCase)
                ? segments[1]
                : segments.FirstOrDefault();

            // entity_id: các segment còn lại (ví dụ /api/Requests/123 -> "123")
            var idParts = segments.Length >= 3
                ? segments.Skip(2).ToArray()
                : Array.Empty<string>();

            var entityId = idParts.Length > 0 ? string.Join("/", idParts) : null;

            return new audit_log
            {
                user_id = userId,
                user_name = user.Identity?.Name ?? user.FindFirstValue("full_name"),
                role_id = user.FindFirstValue("roleid"),
                action = action,
                entity = entity,
                entity_id = entityId,
                new_value = requestBody,
                ip_address = context.Connection.RemoteIpAddress?.ToString(),
                http_method = method,
                path = path.Length > 400 ? path.Substring(0, 400) : path,
                created_at = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)
            };
        }
    }
}
