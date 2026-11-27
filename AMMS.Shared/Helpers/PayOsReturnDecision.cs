namespace AMMS.Shared.Helpers
{
    /// <summary>
    /// Quy tắc quyết định "đã thanh toán" của endpoint payos/return.
    ///
    /// BẤT BIẾN BẢO MẬT: query string `?status=PAID` KHÔNG BAO GIỜ là nguồn xác thực.
    /// Chỉ 2 nguồn được tin:
    ///   1. `paidByApi`       — PayOS API `GetPaymentLinkInformationAsync` trả PAID/SUCCESS
    ///   2. `alreadyPaidInDb` — DB đã có row PAID do webhook xác thực trước đó (idempotent)
    ///
    /// Tách thành hàm thuần để có unit test chặn hồi quy: nếu ai thêm lại
    /// `|| paidByQuery` vào công thức thì test sẽ fail.
    /// </summary>
    public static class PayOsReturnDecision
    {
        public static bool IsPaid(bool paidByApi, bool alreadyPaidInDb)
        {
            return paidByApi || alreadyPaidInDb;
        }

        /// <summary>
        /// True khi FE gửi ?status=PAID nhưng BE không xác nhận -> cần log cảnh báo để điều tra.
        /// </summary>
        public static bool ShouldWarnAboutUnverifiedQuery(bool paidByQuery, bool isPaid)
        {
            return paidByQuery && !isPaid;
        }
    }
}
