using AMMS.Application.Helpers;
using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Interfaces;
using Hangfire;

namespace AMMS.API.Jobs
{
    public sealed class DeliveryHandoverEmailJob
    {
        private readonly IBackgroundJobRepository _jobRepo;
        private readonly IConfiguration _config;
        private readonly IEmailService _emailService;
        private readonly ILogger<DeliveryHandoverEmailJob> _logger;

        public DeliveryHandoverEmailJob(
            IBackgroundJobRepository jobRepo,
            IConfiguration config,
            IEmailService emailService,
            ILogger<DeliveryHandoverEmailJob> logger)
        {
            _jobRepo = jobRepo;
            _config = config;
            _emailService = emailService;
            _logger = logger;
        }

        [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 180, 600 })]
        [DisableConcurrentExecution(timeoutInSeconds: 5 * 60)]
        public async Task RunAsync(int orderId, CancellationToken ct = default)
        {
            _logger.LogInformation(
                "[DeliveryHandoverEmailJob] Start. orderId={OrderId}",
                orderId);

            var ord = await _jobRepo.GetOrderNoTrackingAsync(orderId, ct);

            if (ord == null)
            {
                _logger.LogWarning(
                    "[DeliveryHandoverEmailJob] Order not found. orderId={OrderId}",
                    orderId);
                return;
            }

            var req = await _jobRepo.GetRequestNoTrackingByOrderIdAsync(orderId, ct);

            if (req == null)
            {
                _logger.LogWarning(
                    "[DeliveryHandoverEmailJob] Order request not found. orderId={OrderId}",
                    orderId);
                return;
            }

            if (string.IsNullOrWhiteSpace(req.customer_email))
            {
                _logger.LogWarning(
                    "[DeliveryHandoverEmailJob] Customer email missing. requestId={RequestId}",
                    req.order_request_id);
                return;
            }

            var prod = await _jobRepo.GetProductionForDeliveryEmailAsync(orderId, ct);

            var est = await _jobRepo.GetAcceptedOrLatestEstimateByRequestAsync(
                req.order_request_id,
                req.accepted_estimate_id,
                ct);

            var isDelivery =
                string.Equals(ord.status, "Delivery", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(req.process_status, "Delivery", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prod?.status, "Delivery", StringComparison.OrdinalIgnoreCase);

            if (!isDelivery)
            {
                _logger.LogInformation(
                    "[DeliveryHandoverEmailJob] Skip because status is not Delivery. orderId={OrderId}, orderStatus={OrderStatus}, requestStatus={RequestStatus}, prodStatus={ProdStatus}",
                    orderId,
                    ord.status,
                    req.process_status,
                    prod?.status);
                return;
            }

            var feBase = (_config["Deal:BaseUrlFe"] ?? "").TrimEnd('/');

            if (string.IsNullOrWhiteSpace(feBase))
                throw new InvalidOperationException("Missing Deal:BaseUrlFe");

            var confirmReceiveUrl = $"{feBase}/customer-receive/{req.order_request_id}";

            var html = DeliveryEmailTemplates.BuildDeliveryHandoverEmail(
                req,
                ord,
                prod,
                est,
                confirmReceiveUrl);

            var subject = $"[MES] Đơn hàng {ord.code} đã được bàn giao cho đơn vị vận chuyển";

            await _emailService.SendAsync(req.customer_email, subject, html);

            _logger.LogInformation(
                "[DeliveryHandoverEmailJob] Sent delivery handover email successfully. orderId={OrderId}, requestId={RequestId}, to={To}",
                orderId,
                req.order_request_id,
                req.customer_email);
        }

        private static bool IsDeliveryStatus(string? status)
        {
            return string.Equals(
                status,
                "Delivery",
                StringComparison.OrdinalIgnoreCase);
        }

    }
}
