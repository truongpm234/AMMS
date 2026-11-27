namespace AMMS.Shared.DTOs.Socket
{
    public static class RealtimeGroups
    {
        public const string RequestsAll = "requests:all";
        public static string ByRole(string role) => $"requests:role:{role}";
        public static string Request(int requestId) => $"request:{requestId}";
    }

    /// <summary>
    /// Tên event SignalR — nguồn sự thật duy nhất.
    ///
    /// QUY ƯỚC: kebab-case, lower-case. KHÔNG dùng PascalCase.
    /// Các tên một từ (paid, importing, pending, verified, declined, accepted,
    /// waiting, rejected, production) giữ lower-case.
    ///
    /// Trong giai đoạn chuyển tiếp, BE phát SONG SONG tên cũ (`Paid`, `Importing`)
    /// và tên mới (`paid`, `importing`) để FE không bị mất notification.
    /// Đánh dấu [Obsolete] để nhắc xoá sau 1 sprint.
    /// </summary>
    public static class RealtimeEvents
    {
        /// <summary>Gửi tới Clients.All — event tổng quát nhất, FE nên subscribe.</summary>
        public const string UpdateUi = "update-ui";

        public const string Pending = "pending";
        public const string ConsultantCreateRequest = "consultant-create-request";
        public const string Verified = "verified";
        public const string Declined = "declined";
        public const string Waiting = "waiting";
        public const string Rejected = "rejected";
        public const string Accepted = "accepted";
        public const string Paid = "paid";
        public const string Importing = "importing";
        public const string ConfirmLayout = "confirm-layout";
        public const string Production = "production";
        public const string ApprovedProduction = "approved-production";
        public const string ApproveProduction = "approve-production";
        public const string ProductionMethodApproved = "production-method-approved";
        public const string ProductionReadyCancelled = "production-ready-cancelled";

        // ---- Tên CŨ đang phát song song, sẽ xoá sau 1 sprint ----
        /// <summary>[Obsolete] PascalCase cũ của <see cref="Paid"/>.</summary>
        public const string LegacyPaid = "Paid";

        /// <summary>[Obsolete] PascalCase cũ của <see cref="Importing"/>.</summary>
        public const string LegacyImporting = "Importing";

        /// <summary>[Obsolete] camelCase cũ của <see cref="ConsultantCreateRequest"/>.</summary>
        public const string LegacyConsultantCreateRequest = "consultantCreateRequest";
    }

    public record RequestChangedEvent(
        int? order_id,
        int request_id,
        string? old_status,
        string? new_status,
        string action,
        DateTime changed_at,
        string? changed_by
    );

    public record RequestNoteChangedEvent(
        int request_id,
        string? consultant_note,
        DateTime changed_at
    );
}
