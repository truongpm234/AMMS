using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;
using AMMS.Shared.Helpers;
using Hangfire;

namespace AMMS.API.Jobs
{
    public sealed class AutoStartProductionJob
    {
        private readonly IBackgroundJobRepository _jobRepo;
        private readonly IProductionService _productionService;
        private readonly IAuditLogRepository _auditRepo;
        private readonly ILogger<AutoStartProductionJob> _logger;

        public AutoStartProductionJob(
            IBackgroundJobRepository jobRepo,
            IProductionService productionService,
            IAuditLogRepository auditRepo,
            ILogger<AutoStartProductionJob> logger)
        {
            _jobRepo = jobRepo;
            _productionService = productionService;
            _auditRepo = auditRepo;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 10 * 60)]
        public async Task RunAsync(CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();

            var dueProductions = await _jobRepo.GetDueScheduledProductionsAsync(now, ct);

            if (dueProductions.Count == 0)
            {
                _logger.LogInformation(
                    "[AutoStartProductionJob] No due scheduled productions at {Now}",
                    now);

                return;
            }

            _logger.LogInformation(
                "[AutoStartProductionJob] Found {Count} due productions to auto start at {Now}",
                dueProductions.Count,
                now);

            var successCount = 0;
            var skippedCount = 0;
            var failCount = 0;

            foreach (var item in dueProductions)
            {
                if (ct.IsCancellationRequested)
                    break;

                try
                {
                    /*
                     * Sửa quan trọng:
                     * Gọi start bằng ProdId, không gọi bằng OrderId nữa.
                     */
                    var startedProdId =
                        await _productionService.StartProductionAndPromoteFirstTaskByProdIdAsync(
                            item.ProdId,
                            ct);

                    if (startedProdId.HasValue)
                    {
                        successCount++;

                        _logger.LogInformation(
                            "[AutoStartProductionJob] Auto started production successfully. ProdId={ProdId}, OrderId={OrderId}, ProdKind={ProdKind}, ProductionCode={ProductionCode}, PlannedStart={PlannedStart}",
                            startedProdId.Value,
                            item.OrderId,
                            item.ProdKind,
                            item.ProductionCode,
                            item.PlannedStart);
                    }
                    else
                    {
                        skippedCount++;

                        _logger.LogWarning(
                            "[AutoStartProductionJob] StartProductionAndPromoteFirstTaskByProdIdAsync returned null. ProdId={ProdId}, OrderId={OrderId}, ProdKind={ProdKind}, PlannedStart={PlannedStart}",
                            item.ProdId,
                            item.OrderId,
                            item.ProdKind,
                            item.PlannedStart);
                    }
                }
                catch (InvalidOperationException ex)
                {
                    /*
                     * GROUP/SPLIT có thể tới giờ scheduled nhưng công đoạn trước chưa xong.
                     * Trường hợp này không nên làm crash job, chỉ skip để lần sau chạy lại.
                     */
                    skippedCount++;

                    _logger.LogWarning(
                        ex,
                        "[AutoStartProductionJob] Auto start skipped. ProdId={ProdId}, OrderId={OrderId}, ProdKind={ProdKind}, PlannedStart={PlannedStart}, ProductionStatus={ProductionStatus}, OrderStatus={OrderStatus}. Reason={Reason}",
                        item.ProdId,
                        item.OrderId,
                        item.ProdKind,
                        item.PlannedStart,
                        item.ProductionStatus,
                        item.OrderStatus,
                        ex.Message);
                }
                catch (Exception ex)
                {
                    failCount++;

                    _logger.LogError(
                        ex,
                        "[AutoStartProductionJob] Auto start failed. ProdId={ProdId}, OrderId={OrderId}, ProdKind={ProdKind}, PlannedStart={PlannedStart}, ProductionStatus={ProductionStatus}, OrderStatus={OrderStatus}",
                        item.ProdId,
                        item.OrderId,
                        item.ProdKind,
                        item.PlannedStart,
                        item.ProductionStatus,
                        item.OrderStatus);
                }
            }

            _logger.LogInformation(
                "[AutoStartProductionJob] Done. Success={SuccessCount}, Skipped={SkippedCount}, Failed={FailCount}",
                successCount,
                skippedCount,
                failCount);

            // Audit cho job hệ thống: chỉ ghi khi có thay đổi trạng thái thực sự
            if (successCount > 0 || failCount > 0)
            {
                await _auditRepo.WriteSystemJobAsync(
                    jobName: nameof(AutoStartProductionJob),
                    action: "AUTO_START_PRODUCTION",
                    entity: "productions",
                    detail: $"due={dueProductions.Count}, success={successCount}, skipped={skippedCount}, failed={failCount}",
                    ct: ct);
            }
        }
    }
}