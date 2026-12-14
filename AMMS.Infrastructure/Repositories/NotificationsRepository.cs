using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Shared.Helpers;
using Microsoft.EntityFrameworkCore;

namespace AMMS.Infrastructure.Repositories
{
    public class NotificationsRepository
    {
        private readonly AppDbContext _db;
        public NotificationsRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<notification>> GetNotificationByRoleId(int role_id)
        {
            var res = await _db.notifications.Where(n => n.RoleId == role_id).ToListAsync();
            return res;
        }

        public async Task<List<notification>> StaffGetNoti(string role)
        {
            return await _db.notifications
                .FromSqlInterpolated($@"
            SELECT *
            FROM ""AMMS_DB"".notifications
            WHERE ""AMMS_DB"".unaccent(lower(status::text))
            LIKE ""AMMS_DB"".unaccent(lower({'%' + role + '%'}::text))
        ")
                .ToListAsync();
        }

        public async Task<List<notification>> GetConsultantNotificationUserId(int role_id, int? user_id)
        {
            var res = await _db.notifications.Where(n => n.RoleId == role_id && n.UserId == user_id).ToListAsync();
            return res;
        }

        public async Task<string> CreateNoti(int role_id, string content, int? user_id, int order_request_id, string status)
        {
            var res = new notification();
            res.RoleId = role_id;
            res.OrderRequestId = order_request_id;
            res.Content = content;
            res.UserId = user_id;
            // Cột AMMS_DB.notifications.time là "timestamp with time zone" (timestamptz).
            // Npgsql 8 chỉ chấp nhận DateTime Kind=Utc cho timestamptz; truyền
            // Kind=Unspecified (AppTime.NowVnUnspecified) sẽ ném ArgumentException
            // "Cannot write DateTime with Kind=Unspecified to PostgreSQL type
            // 'timestamp with time zone', only UTC is supported".
            // NowVnAsUtc() giữ giờ VN (không lệch 7 giờ khi hiển thị) nhưng gắn Kind=Utc
            // để ghi được vào cột timestamptz.
            res.Time = AppTime.NowVnAsUtc();
            res.IsCheck = false;
            res.Status = status;
            await _db.notifications.AddAsync(res);
            await _db.SaveChangesAsync();
            return "Success";
        }

        public async Task<string> UpdateNotiManagerApprove(int requestId)
        {
            var res = await _db.notifications.FirstOrDefaultAsync(n => n.OrderRequestId == requestId && n.RoleId == 2);
            if (res != null)
            {
                res.IsCheck = true;
                res.Status = "";
                return "is read";
            }
            return "Failed";
        }

        public async Task<bool> FindAsync(int id)
        {
            var res = await _db.notifications.FirstOrDefaultAsync(n => n.Id == id);
            if (res != null)
            {
                res.IsCheck = true;
                await _db.SaveChangesAsync();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Đánh dấu tất cả thông báo chưa đọc của một role (và user nếu có) thành đã đọc.
        /// </summary>
        public async Task<bool> MarkAllAsReadAsync(int role_id, int? user_id)
        {
            // Lấy query danh sách thông báo chưa đọc dựa theo role_id (giống API GetNotiByRoleId)
            var query = _db.notifications.Where(n => n.RoleId == role_id && n.IsCheck == false);

            // Nếu có user_id (trường hợp của role consultant) thì lọc thêm
            if (user_id.HasValue)
            {
                query = query.Where(n => n.UserId == user_id.Value);
            }

            var unreadNotis = await query.ToListAsync();

            if (!unreadNotis.Any()) return false;

            // Đổi toàn bộ trạng thái thành đã đọc
            foreach (var noti in unreadNotis)
            {
                noti.IsCheck = true;
            }

            _db.notifications.UpdateRange(unreadNotis);
            await _db.SaveChangesAsync();

            return true;
        }
    }
}
