using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace AMMS.Application.Services
{
    public class JWTService
    {
        private readonly IConfiguration _config;
        private readonly IUserService _userService;

        public JWTService(IConfiguration config, IUserService userService)
        {
            _config = config;
            _userService = userService;
        }

        public string GenerateToken(int userId, int? roleId)
        {
            // roleid luôn là số hợp lệ vì mọi policy phân quyền dựa vào claim này.
            // null hoặc <= 0 quy về "0" (không khớp policy nào).
            var roleIdValue = roleId.HasValue && roleId.Value > 0
                ? roleId.Value.ToString()
                : "0";

            if (roleIdValue == "0")
            {
                Console.WriteLine($"[JWT] CẢNH BÁO: user {userId} không có role_id hợp lệ (roleId={roleId}). Token sẽ không qua được policy nào.");
            }

            var claims = new[]
            {
            new Claim("user_id", userId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("roleid", roleIdValue),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config["Jwt:Key"]
                    ?? throw new InvalidOperationException("Jwt:Key chưa được cấu hình."))
            );

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(ResolveExpireMinutes()),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        /// <summary>
        /// Đọc Jwt:ExpireMinutes an toàn: thiếu key hoặc giá trị không phải số
        /// thì dùng mặc định thay vì ném exception làm hỏng luồng login.
        /// </summary>
        private int ResolveExpireMinutes()
        {
            var raw = _config["Jwt:ExpireMinutes"];

            return int.TryParse(raw, out var minutes) && minutes > 0
                ? minutes
                : 60;
        }

        /// <summary>
        /// Tạo JWT cho user đăng nhập bằng Google và trả kèm entity user.
        ///
        /// Trả cả user để controller không phải gọi lại GetUserForGoogleAuth:
        /// DbContext là scoped, gọi hai truy vấn song song/liên tiếp trên cùng
        /// instance sẽ ném "A second operation was started on this context
        /// instance before a previous operation completed".
        /// </summary>
        public async Task<(string Token, user User)> GenerateTokenForGoogleWithUser(
            string email, string name, string googleId)
        {
            /*
             * Google payload có thể thiếu email/name/subject (tuỳ scope hoặc
             * tài khoản). new Claim(type, null) ném ArgumentNullException -> 500.
             */
            if (string.IsNullOrWhiteSpace(email))
                throw new InvalidOperationException("Google token không chứa email.");

            name ??= email;
            googleId ??= string.Empty;

            var user = await _userService.GetUserForGoogleAuth(email, name);
            if (user == null)
                throw new InvalidOperationException("Google user not found or cannot be created.");

            // Đảm bảo roleid luôn có giá trị hợp lệ (xem ghi chú ở GenerateToken)
            var googleRoleIdValue = user.role_id.HasValue && user.role_id.Value > 0
                ? user.role_id.Value.ToString()
                : "0";

            if (googleRoleIdValue == "0")
            {
                Console.WriteLine($"[JWT] CẢNH BÁO: Google user {user.user_id} không có role_id hợp lệ.");
            }

            var claims = new[]
            {
                 new Claim("user_id", user.user_id.ToString()),
                 new Claim(ClaimTypes.NameIdentifier, user.user_id.ToString()),
                 new Claim(ClaimTypes.Email, email),
                 new Claim(ClaimTypes.Name, name),
                 new Claim("roleid", googleRoleIdValue),
                 new Claim("GoogleId", googleId),
                 new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config["Jwt:Key"]
                    ?? throw new InvalidOperationException("Jwt:Key chưa được cấu hình."))
            );

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                // Dùng UtcNow cho nhất quán với GenerateToken; DateTime.Now sẽ lệch
                // theo timezone của server (Linux container chạy UTC).
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: new SigningCredentials(
                    key, SecurityAlgorithms.HmacSha256
                )
            );

            return (new JwtSecurityTokenHandler().WriteToken(token), user);
        }

        /// <summary>
        /// Giữ lại chữ ký cũ cho nơi khác đang dùng (nếu có).
        /// </summary>
        public async Task<string> GenerateTokenForGoogle(string email, string name, string googleId)
        {
            var (token, _) = await GenerateTokenForGoogleWithUser(email, name, googleId);

            return token;
        }
    }
}
