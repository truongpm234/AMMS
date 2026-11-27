using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AMMS.Infrastructure.Entities
{
    /// <summary>
    /// Nhật ký thao tác hệ thống (audit trail).
    /// Ghi lại ai làm gì, khi nào, trên đối tượng nào, giá trị trước/sau.
    ///
    /// Bảng này được tạo thủ công trên DB (dự án không dùng EF Migration):
    /// xem SQL trong README/sql/audit_log.sql
    /// </summary>
    [Table("audit_log", Schema = "AMMS_DB")]
    public class audit_log
    {
        [Key]
        [Column("audit_id")]
        public long audit_id { get; set; }

        /// <summary>ID người thực hiện (null nếu là job hệ thống / ẩn danh).</summary>
        [Column("user_id")]
        public int? user_id { get; set; }

        /// <summary>Tên đăng nhập (lưu lại để truy vết cả khi user bị xoá).</summary>
        [Column("user_name")]
        [MaxLength(120)]
        public string? user_name { get; set; }

        /// <summary>roleid trong JWT: 1=admin, 2=consultant, 3=manager, 4=warehouse, 5=customer, 6=staff</summary>
        [Column("role_id")]
        [MaxLength(20)]
        public string? role_id { get; set; }

        /// <summary>Hành động: CREATE / UPDATE / DELETE / LOGIN / APPROVE / CANCEL ...</summary>
        [Column("action")]
        [MaxLength(50)]
        public string action { get; set; } = null!;

        /// <summary>Tên entity bị tác động, ví dụ "BaseConfigs", "GroupProductions", "Requests".</summary>
        [Column("entity")]
        [MaxLength(100)]
        public string? entity { get; set; }

        /// <summary>Khoá của đối tượng bị tác động (có thể là chuỗi ghép).</summary>
        [Column("entity_id")]
        [MaxLength(200)]
        public string? entity_id { get; set; }

        /// <summary>Giá trị trước khi thay đổi (JSON).</summary>
        [Column("old_value", TypeName = "jsonb")]
        public string? old_value { get; set; }

        /// <summary>Giá trị sau khi thay đổi / dữ liệu gửi lên (JSON).</summary>
        [Column("new_value", TypeName = "jsonb")]
        public string? new_value { get; set; }

        [Column("ip_address")]
        [MaxLength(60)]
        public string? ip_address { get; set; }

        [Column("http_method")]
        [MaxLength(10)]
        public string? http_method { get; set; }

        [Column("path")]
        [MaxLength(400)]
        public string? path { get; set; }

        /// <summary>Ghi chú thêm / lý do.</summary>
        [Column("note")]
        [MaxLength(1000)]
        public string? note { get; set; }

        [Column("created_at", TypeName = "timestamp without time zone")]
        public DateTime created_at { get; set; } = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
    }
}
