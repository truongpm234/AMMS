using AMMS.Application.Helpers;
using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.Helpers;
using Hangfire;

namespace AMMS.API.Jobs
{
    public sealed class AutoSendDealAfterVerifiedJob
    {
        private readonly IBackgroundJobRepository _jobRepo;
        private readonly IDealService _dealService;
        private readonly IAuditLogRepository _auditRepo;
        private readonly ILogger<AutoSendDealAfterVerifiedJob> _logger;

        public AutoSendDealAfterVerifiedJob(
            IBackgroundJobRepository jobRepo,
            IDealService dealService,
            IAuditLogRepository auditRepo,
            ILogger<AutoSendDealAfterVerifiedJob> logger)
        {
            _jobRepo = jobRepo;
            _dealService = dealService;
            _auditRepo = auditRepo;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 10 * 60)]
        public async Task RunAsync(CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();
            var verifiedBefore = now.AddHours(-24);

            var candidateIds = await _jobRepo.GetVerifiedDealRequestIdsAsync(now, ct);

            if (candidateIds.Count == 0)
            {
                _logger.LogInformation(
                    "[AutoSendDealAfterVerifiedJob] No eligible verified requests older than 24h");
                return;
            }

            _logger.LogInformation(
                "[AutoSendDealAfterVerifiedJob] Found {Count} eligible requests for auto send-deal",
                candidateIds.Count);

            foreach (var requestId in candidateIds)
            {
                if (ct.IsCancellationRequested)
                    break;

                try
                {
                    await _dealService.SendDealAndEmailAsync(requestId);

                    _logger.LogInformation(
                        "[AutoSendDealAfterVerifiedJob] Auto send-deal success. RequestId={RequestId}",
                        requestId);
                }
                catch (InvalidOperationException ex)
                {
                    _logger.LogWarning(
                        ex,
                        "[AutoSendDealAfterVerifiedJob] Skip RequestId={RequestId}. State changed or already sent.",
                        requestId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[AutoSendDealAfterVerifiedJob] Auto send-deal failed. RequestId={RequestId}",
                        requestId);
                }
            }

            _logger.LogInformation(
                "[AutoSendDealAfterVerifiedJob] Finished processing {Count} request(s)",
                candidateIds.Count);

            if (candidateIds.Count > 0)
            {
                await _auditRepo.WriteSystemJobAsync(
                    jobName: nameof(AutoSendDealAfterVerifiedJob),
                    action: "AUTO_SEND_DEAL",
                    entity: "order_request",
                    detail: $"candidates={candidateIds.Count}",
                    ct: ct);
            }
        }
    }
}