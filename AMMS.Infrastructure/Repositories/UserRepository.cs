using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.DTOs.User;
using AMMS.Shared.Helpers;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _db;

        public UserRepository(AppDbContext db) => _db = db;

        public async Task<UserLoginResponseDto?> GetUserByUsernamePassword(UserLoginRequestDto req)
        {
            /*
             * Bảng users KHÔNG có unique index trên email (chỉ username là unique),
             * nên một email có thể gắn với nhiều tài khoản khác role — ví dụ
             * "khanhtnse184544@fpt.edu.vn" vừa là executive_in vừa là admin.
             *
             * Query cũ không có OrderBy nên thứ tự dòng do PostgreSQL quyết định:
             * đăng nhập bằng email có thể trả về nhầm tài khoản role thấp -> 403
             * ở các endpoint yêu cầu policy admin/manager.
             *
             * Ưu tiên: khớp username chính xác trước, sau đó mới tới email;
             * trong cùng nhóm lấy user_id nhỏ nhất để kết quả ổn định.
             */
            var user = await _db.users
                .Where(u => u.username == req.user_name || u.email == req.email)
                .OrderBy(u => u.username == req.user_name ? 0 : 1)
                .ThenBy(u => u.user_id)
                .FirstOrDefaultAsync();

            if (user == null)
                return null;

            /*
             * BCrypt.Verify ném ArgumentNullException khi hash null (user tạo qua
             * Google hoặc admin tạo không đặt mật khẩu) -> 500 thay vì 401.
             * Coi như sai mật khẩu.
             */
            if (string.IsNullOrEmpty(user.password_hash) || string.IsNullOrEmpty(req.password))
                return null;

            bool isValidPassword = BCrypt.Net.BCrypt.Verify(
                req.password,
                user.password_hash
            );

            if (!isValidPassword)
                return null;

            return new UserLoginResponseDto
            {
                full_name = user.full_name,
                user_id = user.user_id,
                role_id = user.role_id
            };
        }

        public async Task<UserRegisterResponseDto> CreateNewUser(UserRegisterRequestDto req)
        {
            /*
             * users.username có unique index. Không kiểm tra trước sẽ khiến
             * SaveChangesAsync ném DbUpdateException (23505) -> 500 thay vì
             * một phản hồi nghiệp vụ bình thường.
             */
            var usernameTaken = await _db.users
                .AsNoTracking()
                .AnyAsync(u => u.username == req.user_name);

            if (usernameTaken)
            {
                return new UserRegisterResponseDto
                {
                    status = "Register Failed",
                };
            }

            // BCrypt.HashPassword(null) ném ArgumentNullException -> 500.
            if (string.IsNullOrEmpty(req.password))
            {
                return new UserRegisterResponseDto
                {
                    status = "Register Failed",
                };
            }

            var pass_hash = BCrypt.Net.BCrypt.HashPassword(req.password);
            var newUser = new user();
            newUser.username = req.user_name;
            newUser.password_hash = pass_hash;
            newUser.full_name = req.full_name;
            newUser.created_at = AppTime.NowVnUnspecified();
            newUser.is_active = true;
            newUser.role_id = 6;
            newUser.phone_number = req.phone_number;
            newUser.email = req.email;

            _db.users.Add(newUser);
            await _db.SaveChangesAsync();

            return new UserRegisterResponseDto
            {
                status = "201",
                user_id = newUser.user_id,
                full_name = newUser.full_name,
                role_id = newUser.role_id,
            };
        }

        public async Task<user?> GetUserForGoogleAuth(string email, string name)
        {
            /*
             * Dùng FirstOrDefault thay SingleOrDefault: bảng users KHÔNG có unique
             * constraint trên email, nên có thể tồn tại nhiều dòng cùng email.
             * SingleOrDefault sẽ ném InvalidOperationException -> 500 khi login Google.
             * Lấy user_id nhỏ nhất để kết quả ổn định giữa các lần gọi.
             */
            var exitUser = await _db.users
                .OrderBy(u => u.user_id)
                .FirstOrDefaultAsync(u => u.email == email);

            var newUser = new user();
            if (exitUser == null)
            {
                /*
                 * users.username có unique index. Nếu đã tồn tại một tài khoản
                 * dùng username = email này (ví dụ user tạo tay trước đó nhưng
                 * cột email để trống), SaveChangesAsync sẽ ném 23505 -> 500.
                 * Kiểm tra trước và trả null để controller báo lỗi rõ ràng.
                 */
                var usernameTaken = await _db.users
                    .AsNoTracking()
                    .AnyAsync(u => u.username == email);

                if (usernameTaken)
                    return null;

                newUser.email = email;
                newUser.username = email;
                newUser.password_hash = "null123";
                newUser.full_name = name;
                newUser.created_at = AppTime.NowVnUnspecified();
                newUser.is_active = true;
                newUser.role_id = 5;
                _db.users.Add(newUser);
                await _db.SaveChangesAsync();
                return newUser;
            }
            return exitUser;
        }

        public async Task<user?> UpdateCreateUser(UserUpdateCreateDto new_user, int? user_id)
        {
            var updateUser = await _db.users
                .FirstOrDefaultAsync(u => u.user_id == user_id);

            try
            {
                if (updateUser != null)
                {
                    updateUser.password_hash = new_user.user_password != null ? BCrypt.Net.BCrypt.HashPassword(new_user.user_password) : updateUser.password_hash;

                    updateUser.phone_number = new_user.user_phone ?? updateUser.phone_number;
                    updateUser.full_name = new_user.full_name ?? updateUser.full_name;
                    updateUser.role_id = new_user.role_id ?? updateUser.role_id;
                    updateUser.is_active = new_user.is_active ?? updateUser.is_active;
                    _db.users.Update(updateUser);
                    await _db.SaveChangesAsync();
                    return updateUser;
                }
                else
                {
                    /*
                     * users.username có unique index. Kiểm tra trùng trước khi
                     * insert để trả lỗi nghiệp vụ thay vì DbUpdateException -> 500.
                     */
                    var usernameTaken = await _db.users
                        .AsNoTracking()
                        .AnyAsync(u => u.username == new_user.user_name);

                    if (usernameTaken)
                        return null;

                    var newUser = new user();
                    newUser.email = new_user.user_email;
                    newUser.username = new_user.user_name;
                    // user_password có thể null khi admin tạo user không đặt mật khẩu;
                    // BCrypt.HashPassword(null) ném ArgumentNullException -> 500.
                    newUser.password_hash = string.IsNullOrEmpty(new_user.user_password)
                        ? null
                        : BCrypt.Net.BCrypt.HashPassword(new_user.user_password);
                    newUser.phone_number = new_user.user_phone;
                    newUser.full_name = new_user.full_name;
                    newUser.role_id = new_user.role_id;
                    newUser.created_at = AppTime.NowVnUnspecified();
                    _db.users.Add(newUser);
                    await _db.SaveChangesAsync();
                    return newUser;
                }
            }
            catch (Exception e)
            {
                throw new Exception("ERROR", e);
            }
        }

        public async Task<bool> ResetPassword(string newPassword, string email)
        {
            // BCrypt.HashPassword(null) ném ArgumentNullException -> 500.
            if (string.IsNullOrEmpty(newPassword))
                return false;

            var user = await GetUserByEmail(email);
            if (user != null)
            {
                user.password_hash = BCrypt.Net.BCrypt.HashPassword(newPassword);
                _db.users.Update(user);
                await _db.SaveChangesAsync();
                return true;
            }
            return false;
        }

        public async Task<user?> GetUserByEmail(string email)
        {
            /*
             * FirstOrDefault thay SingleOrDefault: email không unique nên có thể
             * có nhiều dòng trùng. SingleOrDefault ném exception -> 500 ở
             * forgot-password / reset-password.
             */
            return await _db.users
                .OrderBy(u => u.user_id)
                .FirstOrDefaultAsync(u => u.email == email);
        }

        public async Task<List<UserListItemDto>> GetAllUser()
        {
            /*
             * Projection ngay trong SQL: không load navigation property và
             * không bao giờ đọc password_hash ra khỏi DB.
             */
            return await _db.users
                .AsNoTracking()
                .OrderBy(u => u.user_id)
                .Select(u => new UserListItemDto
                {
                    user_id = u.user_id,
                    username = u.username,
                    email = u.email,
                    full_name = u.full_name,
                    phone_number = u.phone_number,
                    role_id = u.role_id,
                    role_name = u.role != null ? u.role.role_name : null,
                    is_active = u.is_active,
                    created_at = u.created_at
                })
                .ToListAsync();
        }

        public async Task<user?> GetByIdAsync(int userId, CancellationToken ct = default)
        {
            return await _db.users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.user_id == userId, ct);
        }

        public async Task<AssignedConsultantSummaryDto?> GetAssignedConsultantSummaryAsync(int userId, CancellationToken ct = default)
        {
            return await _db.users
                .AsNoTracking()
                .Where(x => x.user_id == userId)
                .Select(x => new AssignedConsultantSummaryDto
                {
                    user_id = x.user_id,
                    username = x.username,
                    full_name = x.full_name,
                    email = x.email,
                    phone_number = x.phone_number,
                    role_id = x.role_id,
                    is_active = x.is_active,
                    created_at = x.created_at
                })
                .FirstOrDefaultAsync(ct);
        }

        public async Task<string?> GetPhoneNumberByUserIdAsync(int userId, CancellationToken ct = default)
        {
            return await _db.users
                .AsNoTracking()
                .Where(x => x.user_id == userId)
                .Select(x => x.phone_number)
                .FirstOrDefaultAsync(ct);
        }

        public async Task<user?> UpdateProfileAsync(
    int userId,
    UpdateProfileDto dto,
    CancellationToken ct = default)
        {
            var user = await _db.users
                .FirstOrDefaultAsync(x => x.user_id == userId, ct);

            if (user == null)
                return null;

            if (!string.IsNullOrWhiteSpace(dto.full_name))
                user.full_name = dto.full_name.Trim();

            if (!string.IsNullOrWhiteSpace(dto.phone_number))
                user.phone_number = dto.phone_number.Trim();

            if (!string.IsNullOrWhiteSpace(dto.email))
                user.email = dto.email.Trim();

            await _db.SaveChangesAsync(ct);

            return user;
        }

        public async Task<bool> AddAddressAsync(int userId, string address)
        {
            var user = await _db.users
                .FirstOrDefaultAsync(x => x.user_id == userId);

            if (user == null)
                return false;

            user.address ??= new List<string>();

            address = address.Trim();

            if (!user.address.Contains(address))
            {
                user.address.Add(address);
            }

            await _db.SaveChangesAsync();

            return true;
        }

        public async Task<bool> DeleteAddressAsync(int userId, int index)
        {
            var user = await _db.users
                .FirstOrDefaultAsync(x => x.user_id == userId);

            if (user == null || user.address == null)
                return false;

            if (index < 0 || index >= user.address.Count)
                return false;

            user.address.RemoveAt(index);

            await _db.SaveChangesAsync();

            return true;
        }
    }
}
