using AMMS.Application.Interfaces;
using AMMS.Shared.DTOs.Exceptions;
using AMMS.Shared.DTOs.PayOS;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AMMS.Application.Services
{
    public sealed class PayOsService : IPayOsService
    {
        private readonly HttpClient _http;
        private readonly PayOsOptions _opt;

        public PayOsService(HttpClient http, IOptions<PayOsOptions> opt)
        {
            _http = http;
            _opt = opt.Value;
        }

        public async Task<PayOsResultDto> CreatePaymentLinkAsync(long orderCode, int amount, string description, string buyerName, string buyerEmail, string buyerPhone, string returnUrl, string cancelUrl, CancellationToken ct = default)
        {
            var dataToSign = $"amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}";
            var signature = HmacSha256Hex(_opt.ChecksumKey, dataToSign);

            var req = new
            {
                orderCode,
                amount,
                description,
                buyerName,
                buyerEmail,
                buyerPhone,
                cancelUrl,
                returnUrl,
                signature
            };

            using var msg = new HttpRequestMessage(HttpMethod.Post, $"{_opt.BaseUrl}/v2/payment-requests");
            msg.Headers.Add("x-client-id", _opt.ClientId);
            msg.Headers.Add("x-api-key", _opt.ApiKey);
            msg.Content = JsonContent.Create(req);

            var res = await _http.SendAsync(msg, ct);
            var rawResponse = await res.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(rawResponse);

            var root = doc.RootElement;
            var code = root.TryGetProperty("code", out var c) ? (c.GetString() ?? "") : "";
            var hasData = root.TryGetProperty("data", out var data);

            if (code == "00" && hasData)
                return MapPayOsDataToDto(data, orderCode, description, amount, rawResponse);

            if (hasData && !string.Equals(code, "", StringComparison.Ordinal))
            {
                return MapPayOsDataToDto(data, orderCode, description, amount, rawResponse);
            }

            throw new PayOsException($"PayOS Error: {rawResponse}");
        }

        private static DateTime? GetDateTime(JsonElement data, params string[] names)
        {
            foreach (var name in names)
            {
                if (!data.TryGetProperty(name, out var p))
                    continue;

                if (p.ValueKind == JsonValueKind.String &&
                    DateTime.TryParse(p.GetString(), out var dt))
                {
                    return dt;
                }

                if (p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var unix))
                {
                    try
                    {
                        return DateTimeOffset.FromUnixTimeSeconds(unix).DateTime;
                    }
                    catch
                    {
                    }
                }
            }

            return null;
        }

        private static PayOsResultDto MapPayOsDataToDto(JsonElement data, long orderCode, string description, int amount, string raw)
        {
            string? GetString(string name) =>
                data.TryGetProperty(name, out var p) ? p.GetString() : null;

            int? GetInt(string name)
            {
                if (!data.TryGetProperty(name, out var p)) return null;
                if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v)) return v;
                if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out var s)) return s;
                return null;
            }

            long? GetLong(string name)
            {
                if (!data.TryGetProperty(name, out var p)) return null;
                if (p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var v)) return v;
                if (p.ValueKind == JsonValueKind.String && long.TryParse(p.GetString(), out var s)) return s;
                return null;
            }

            var dto = new PayOsResultDto
            {
                expired_at = GetDateTime(data, "expiredAt", "expiresAt", "expired_at"),

                order_code = GetLong("orderCode") ?? orderCode,
                check_out_url = GetString("checkoutUrl"),
                qr_code = GetString("qrCode"),
                account_number = GetString("accountNumber"),
                account_name = GetString("accountName"),
                bin = GetString("bin"),
                amount = GetInt("amount") ?? amount,
                status = GetString("status") ?? "PENDING",
                description = GetString("description") ?? description,
                payment_link_id = GetString("paymentLinkId"),
                transaction_id = GetString("transactionId") ?? GetString("reference"),
                raw_json = raw
            };

            if (string.IsNullOrWhiteSpace(dto.check_out_url))
                throw new PayOsException("PayOS response missing checkoutUrl");

            return dto;
        }

        private static int? TryGetInt32Flexible(JsonElement obj, string propName)
        {
            if (!obj.TryGetProperty(propName, out var p)) return null;

            return p.ValueKind switch
            {
                JsonValueKind.Number => p.TryGetInt32(out var n) ? n : null,
                JsonValueKind.String => int.TryParse(p.GetString(), out var s) ? s : null,
                _ => null
            };
        }

        public async Task<PayOsResultDto?> GetPaymentLinkInformationAsync(long orderCode, CancellationToken ct = default)
        {
            using var msg = new HttpRequestMessage(HttpMethod.Get, $"{_opt.BaseUrl}/v2/payment-requests/{orderCode}");
            msg.Headers.Add("x-client-id", _opt.ClientId);
            msg.Headers.Add("x-api-key", _opt.ApiKey);

            var res = await _http.SendAsync(msg, ct);
            var raw = await res.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;

            if (!root.TryGetProperty("data", out var data))
                return null;

            return new PayOsResultDto
            {
                expired_at = GetDateTime(data, "expiredAt", "expiresAt", "expired_at"),
                order_code = orderCode,
                raw_json = raw,

                status = GetString(data, "status"),
                amount = TryGetInt32Flexible(data, "amount"),
                check_out_url = GetString(data, "checkoutUrl"),
                qr_code = GetString(data, "qrCode"),
                account_number = GetString(data, "accountNumber"),
                account_name = GetString(data, "accountName"),
                bin = GetString(data, "bin"),
                description = GetString(data, "description"),
                payment_link_id = GetString(data, "paymentLinkId") ?? GetString(data, "id"),
                transaction_id = GetString(data, "transactionId") ?? GetString(data, "reference"),
            };
        }

        private string? GetString(JsonElement element, string propName)
        {
            return element.TryGetProperty(propName, out var prop) ? prop.GetString() : null;
        }

        private static string HmacSha256Hex(string key, string data)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public async Task ConfirmWebhookAsync(CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_opt.WebhookUrl))
                throw new InvalidOperationException("PayOS:WebhookUrl is missing.");

            using var msg = new HttpRequestMessage(
                HttpMethod.Post,
                $"{_opt.BaseUrl.TrimEnd('/')}/confirm-webhook");

            msg.Headers.Add("x-client-id", _opt.ClientId);
            msg.Headers.Add("x-api-key", _opt.ApiKey);
            msg.Content = JsonContent.Create(new
            {
                webhookUrl = _opt.WebhookUrl
            });

            var res = await _http.SendAsync(msg, ct);
            var raw = await res.Content.ReadAsStringAsync(ct);

            if (!res.IsSuccessStatusCode)
                throw new PayOsException($"Confirm webhook failed: {(int)res.StatusCode} - {raw}");
        }
    }
}
