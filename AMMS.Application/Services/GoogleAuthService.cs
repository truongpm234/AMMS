using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;

public class GoogleAuthService
{
    /// <summary>
    /// Danh sách Client ID được chấp nhận (aud) — hỗ trợ nhiều client:
    /// Web (GoogleAuth:ClientId) + các client khác (GoogleAuth:ClientIds, phân tách bằng dấu phẩy),
    /// ví dụ Android client ID cho app mobile.
    /// </summary>
    private readonly string[] _clientIds;

    public GoogleAuthService(IConfiguration config)
    {
        _clientIds = BuildAudiences(config);
    }

    public IReadOnlyList<string> ClientIds => _clientIds;

    public async Task<GoogleJsonWebSignature.Payload> VerifyToken(string idToken)
    {
        if (string.IsNullOrWhiteSpace(idToken))
            throw new InvalidOperationException("Thiếu id_token để xác thực Google.");

        if (_clientIds.Length == 0)
            throw new InvalidOperationException(
                "Google login chưa được cấu hình: thiếu GoogleAuth:ClientId trong appsettings.json (hoặc biến môi trường GoogleAuth__ClientId).");

        return await GoogleJsonWebSignature.ValidateAsync(
            idToken,
            new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = _clientIds
            });
    }

    /// <summary>
    /// Gộp GoogleAuth:ClientId (client chính) và GoogleAuth:ClientIds (danh sách bổ sung),
    /// loại bỏ phần tử rỗng / trùng lặp.
    /// </summary>
    private static string[] BuildAudiences(IConfiguration config)
    {
        var result = new List<string>();

        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;

            foreach (var item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!result.Contains(item, StringComparer.Ordinal))
                    result.Add(item);
            }
        }

        Add(config["GoogleAuth:ClientId"]);
        Add(config["GoogleAuth:ClientIds"]);

        return result.ToArray();
    }
}