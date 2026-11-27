using AMMS.Shared.Helpers;
using Xunit;

namespace AMMS.Tests
{
    /// <summary>
    /// Khoá bất biến bảo mật: `?status=PAID` trên query string không được dùng để
    /// quyết định đã thanh toán — chỉ tin PayOS API và row PAID trong DB.
    /// </summary>
    public class PayOsReturnDecisionTests
    {
        [Fact(DisplayName = "PayOS API xác nhận PAID -> ghi nhận thanh toán")]
        public void ApiSaysPaid_Records()
        {
            Assert.True(PayOsReturnDecision.IsPaid(paidByApi: true, alreadyPaidInDb: false));
        }

        [Fact(DisplayName = "Webhook đã ghi DB PAID -> idempotent, vẫn coi là đã trả")]
        public void AlreadyPaidInDb_Records()
        {
            Assert.True(PayOsReturnDecision.IsPaid(paidByApi: false, alreadyPaidInDb: true));
        }

        [Fact(DisplayName = "YC-NEW-5: chỉ có query ?status=PAID -> KHÔNG ghi nhận thanh toán")]
        public void QueryOnly_DoesNotRecord()
        {
            // Đây chính là lỗ hổng cũ. Nếu test này fail nghĩa là đã tái xuất lỗ hổng.
            Assert.False(PayOsReturnDecision.IsPaid(paidByApi: false, alreadyPaidInDb: false));
        }

        [Fact(DisplayName = "PayOS API không gọi được + chưa có DB -> KHÔNG ghi nhận")]
        public void ApiUnreachable_NoDb_DoesNotRecord()
        {
            Assert.False(PayOsReturnDecision.IsPaid(paidByApi: false, alreadyPaidInDb: false));
        }

        [Fact(DisplayName = "Query PAID nhưng không xác minh được -> phải log cảnh báo")]
        public void QueryPaidButUnconfirmed_TriggersWarning()
        {
            var isPaid = PayOsReturnDecision.IsPaid(paidByApi: false, alreadyPaidInDb: false);

            Assert.True(PayOsReturnDecision.ShouldWarnAboutUnverifiedQuery(
                paidByQuery: true, isPaid: isPaid));
        }

        [Fact(DisplayName = "Query PAID và đã xác minh -> không cảnh báo")]
        public void QueryPaidAndConfirmed_NoWarning()
        {
            var isPaid = PayOsReturnDecision.IsPaid(paidByApi: true, alreadyPaidInDb: false);

            Assert.False(PayOsReturnDecision.ShouldWarnAboutUnverifiedQuery(
                paidByQuery: true, isPaid: isPaid));
        }
    }
}
