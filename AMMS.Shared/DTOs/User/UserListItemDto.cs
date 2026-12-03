namespace AMMS.Shared.DTOs.User
{
    /// <summary>
    /// Một dòng trong danh sách user trả về cho admin/manager.
    ///
    /// Không trả entity `user` trực tiếp vì entity có navigation property
    /// (productions, role, stock_moves, assigned_order_requests) và chứa
    /// password_hash. Serialize entity sẽ ném vòng lặp tham chiếu -> 500.
    /// </summary>
    public class UserListItemDto
    {
        public int user_id { get; set; }
        public string username { get; set; } = null!;
        public string? email { get; set; }
        public string? full_name { get; set; }
        public string? phone_number { get; set; }
        public int? role_id { get; set; }
        public string? role_name { get; set; }
        public bool? is_active { get; set; }
        public DateTime? created_at { get; set; }
    }
}
