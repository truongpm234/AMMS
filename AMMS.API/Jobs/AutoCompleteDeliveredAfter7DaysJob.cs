using AMMS.Application.Helpers;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.Helpers;
using Hangfire;

namespace AMMS.API.Jobs
{
    public sealed class AutoCompleteDeliveredAfter7DaysJob
    {
        private readonly IBackgroundJobRepository _jobRepo;
        private readonly IAuditLogRepository _auditRepo;
        private readonly ILogger<AutoCompleteDeliveredAfter7DaysJob> _logger;

        public AutoCompleteDeliveredAfter7DaysJob(
            IBackgroundJobRepository jobRepo,
            IAuditLogRepository auditRepo,
            ILogger<AutoCompleteDeliveredAfter7DaysJob> logger)
        {
            _jobRepo = jobRepo;
            _auditRepo = auditRepo;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 10 * 60)]
        public async Task RunAsync(CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();
            var cutoff = now.AddDays(-7);

            var candidateIds = await _jobRepo.GetDeliveredOrderIdsBeforeAsync(cutoff, ct);

            if (candidateIds.Count == 0)
            {
                _logger.LogInformation(
                    "[AutoCompleteDeliveredAfter7DaysJob] No delivery orders overdue 7 days at {Now}",
                    now);
                return;
            }

            _logger.LogInformation(
                "[AutoCompleteDeliveredAfter7DaysJob] Found {Count} overdue delivery orders to auto complete",
                candidateIds.Count);

            var successCount = 0;
            var skipCount = 0;
            var failCount = 0;

            foreach (var orderId in candidateIds)
            {
                if (ct.IsCancellationRequested)
                    break;

                try
                {
                    var updated = await _jobRepo.ExecuteInTransactionAsync(async txCt =>
                    {
                        var order = await _jobRepo.GetOrderTrackingAsync(orderId, txCt);

                        if (order == null)
                            return false;

                        // kiểm tra lại lần cuối để tránh race condition
                        if (!string.Equals(order.status, "Delivery", StringComparison.OrdinalIgnoreCase))
                            return false;

                        if (!order.confirmed_delivery_at.HasValue || order.confirmed_delivery_at.Value > cutoff)
                            return false;

                        var request = await _jobRepo.GetRequestTrackingByOrderIdAsync(orderId, txCt);
                        var productions = await _jobRepo.GetProductionsTrackingByOrderIdAsync(orderId, txCt);

                        order.status = "Completed";

                        if (request != null &&
                            string.Equals(request.process_status, "Delivery", StringComparison.OrdinalIgnoreCase))
                        {
                            request.process_status = "Completed";
                        }

                        foreach (var prod in productions)
                        {
                            if (string.Equals(prod.status, "Delivery", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(prod.status, "Importing", StringComparison.OrdinalIgnoreCase))
                            {
                                prod.status = "Completed";
                            }

                            if (prod.end_date == null)
                                prod.end_date = now;
                        }

                        await _jobRepo.SaveChangesAsync(txCt);
                        return true;
                    }, ct);

                    if (updated)
                    {
                        successCount++;
                        _logger.LogInformation(
                            "[AutoCompleteDeliveredAfter7DaysJob] Auto completed order successfully. OrderId={OrderId}",
                            orderId);
                    }
                    else
                    {
                        skipCount++;
                        _logger.LogInformation(
                            "[AutoCompleteDeliveredAfter7DaysJob] Skip order because state changed. OrderId={OrderId}",
                            orderId);
                    }
                }
                catch (Exception ex)
                {
                    failCount++;
                    _logger.LogError(
                        ex,
                        "[AutoCompleteDeliveredAfter7DaysJob] Auto complete failed. OrderId={OrderId}",
                        orderId);
                }
            }

            _logger.LogInformation(
                "[AutoCompleteDeliveredAfter7DaysJob] Done. Success={SuccessCount}, Skipped={SkipCount}, Failed={FailCount}",
                successCount,
                skipCount,
                failCount);

            if (successCount > 0 || failCount > 0)
            {
                await _auditRepo.WriteSystemJobAsync(
                    jobName: nameof(AutoCompleteDeliveredAfter7DaysJob),
                    action: "AUTO_COMPLETE_DELIVERED",
                    entity: "orders",
                    detail: $"success={successCount}, skipped={skipCount}, failed={failCount}",
                    ct: ct);
            }
        }
    }
}