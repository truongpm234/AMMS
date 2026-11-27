using AMMS.Application.Helpers;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.Helpers;
using Hangfire;

namespace AMMS.API.Jobs
{
    public sealed class AutoCancelPendingRequestAfter3DaysJob
    {
        private readonly IBackgroundJobRepository _jobRepo;
        private readonly IAuditLogRepository _auditRepo;
        private readonly ILogger<AutoCancelPendingRequestAfter3DaysJob> _logger;

        public AutoCancelPendingRequestAfter3DaysJob(
            IBackgroundJobRepository jobRepo,
            IAuditLogRepository auditRepo,
            ILogger<AutoCancelPendingRequestAfter3DaysJob> logger)
        {
            _jobRepo = jobRepo;
            _auditRepo = auditRepo;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 10 * 60)]
        public async Task RunAsync(CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();
            var cutoff = now.AddDays(-3);
            const string cancelReason = "Yêu cầu bị hủy do hệ thống quá tải";

            var candidateIds = await _jobRepo.GetStalePendingRequestIdsAsync(cutoff, ct);

            if (candidateIds.Count == 0)
            {
                _logger.LogInformation(
                    "[AutoCancelPendingRequestAfter3DaysJob] No pending requests older than 3 days at {Now}",
                    now);
                return;
            }

            _logger.LogInformation(
                "[AutoCancelPendingRequestAfter3DaysJob] Found {Count} pending requests overdue 3 days",
                candidateIds.Count);

            var successCount = 0;
            var skipCount = 0;
            var failCount = 0;

            foreach (var requestId in candidateIds)
            {
                if (ct.IsCancellationRequested)
                    break;

                try
                {
                    var updated = await _jobRepo.ExecuteInTransactionAsync(async txCt =>
                    {
                        var req = await _jobRepo.GetRequestTrackingByIdAsync(requestId, txCt);

                        if (req == null)
                            return false;

                        if (!string.Equals(req.process_status, "Pending", StringComparison.OrdinalIgnoreCase))
                            return false;

                        if (!req.order_request_date.HasValue || req.order_request_date.Value > cutoff)
                            return false;

                        req.process_status = "Cancel";
                        req.reason = cancelReason;

                        await _jobRepo.SaveChangesAsync(txCt);
                        return true;
                    }, ct);

                    if (updated)
                    {
                        successCount++;
                        _logger.LogInformation(
                            "[AutoCancelPendingRequestAfter3DaysJob] Auto cancelled request successfully. RequestId={RequestId}",
                            requestId);
                    }
                    else
                    {
                        skipCount++;
                        _logger.LogInformation(
                            "[AutoCancelPendingRequestAfter3DaysJob] Skip request because state changed. RequestId={RequestId}",
                            requestId);
                    }
                }
                catch (Exception ex)
                {
                    failCount++;
                    _logger.LogError(
                        ex,
                        "[AutoCancelPendingRequestAfter3DaysJob] Auto cancel failed. RequestId={RequestId}",
                        requestId);
                }
            }

            _logger.LogInformation(
                "[AutoCancelPendingRequestAfter3DaysJob] Done. Success={SuccessCount}, Skipped={SkipCount}, Failed={FailCount}",
                successCount,
                skipCount,
                failCount);

            if (successCount > 0 || failCount > 0)
            {
                await _auditRepo.WriteSystemJobAsync(
                    jobName: nameof(AutoCancelPendingRequestAfter3DaysJob),
                    action: "AUTO_CANCEL_REQUEST",
                    entity: "order_request",
                    detail: $"success={successCount}, skipped={skipCount}, failed={failCount}",
                    ct: ct);
            }
        }
    }
}