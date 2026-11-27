using AMMS.Application.Helpers;
using AMMS.Application.Interfaces;
using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.Constants;
using AMMS.Shared.DTOs.Payments;
using AMMS.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using System.Text.Json;
using AMMS.Shared.DTOs.PayOS;

namespace AMMS.Application.Services
{
    public class PaymentsService : IPaymentsService
    {
        private readonly IRequestService _requestService;
        private readonly IDealService _dealService;
        private readonly IPaymentRepository _paymentRepo;
        private readonly ILogger<PaymentsService> _logger;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly IBaseConfigRepository _baseconfigRepo;
        private readonly ICloudinaryFileStorageService _cloudinaryStorage;
        private readonly IPayOsService _payOs;
        public PaymentsService(
            IRequestService requestService,
            IDealService dealService,
            IPaymentRepository paymentRepo,
            ILogger<PaymentsService> logger, IConfiguration config, 
            IWebHostEnvironment env, IBaseConfigRepository baseconfigRepo, 
            ICloudinaryFileStorageService cloudinaryStorage, IPayOsService payOs)
        {
            _requestService = requestService;
            _dealService = dealService;
            _paymentRepo = paymentRepo;
            _logger = logger;
            _config = config;
            _env = env;
            _baseconfigRepo = baseconfigRepo;
            _cloudinaryStorage = cloudinaryStorage;
            _payOs = payOs;
        }

        public Task<payment?> GetPaidByProviderOrderCodeAsync(string provider, long orderCode, CancellationToken ct = default)
        {
            return _paymentRepo.GetPaidByProviderOrderCodeAsync(provider, orderCode, ct);
        }

        public Task<payment?> GetLatestByRequestIdAsync(int orderRequestId, CancellationToken ct = default)
        {
            return _paymentRepo.GetLatestByRequestIdAsync(orderRequestId, ct);
        }

        public async Task<payment?> GetLatestPendingByRequestIdAsync(int requestId, CancellationToken ct)
        {
            return await _paymentRepo.GetLatestPendingByRequestIdAsync(requestId, ct);
        }

        public async Task UpsertPendingAsync(payment p, CancellationToken ct)
        {
            await _paymentRepo.UpsertPendingAsync(p, ct);
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            return _paymentRepo.SaveChangesAsync(ct);
        }

        public async Task<payment?> GetLatestPendingByRequestIdAndEstimateIdAsync(int requestId, int estimateId, CancellationToken ct = default)
        {
            return await _paymentRepo.GetLatestPendingByRequestIdAndEstimateIdAsync(requestId, estimateId, ct);
        }

        public async Task<payment?> GetByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            return await _paymentRepo.GetByOrderCodeAsync(orderCode, ct);
        }

        public async Task<payment?> GetLatestByRequestIdAndEstimateIdAsync(int requestId, int estimateId, CancellationToken ct = default)
        {
            return await _paymentRepo.GetLatestByRequestIdAndEstimateIdAsync(requestId, estimateId, ct);
        }

        public async Task<payment?> GetLatestPendingByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default)
        {
            return await _paymentRepo.GetLatestPendingByRequestIdAndTypeAsync(requestId, paymentType, ct);
        }

        public async Task<payment?> GetLatestByRequestIdAndTypeAsync(int requestId, string paymentType, CancellationToken ct = default)
        {
            return await _paymentRepo.GetLatestByRequestIdAndTypeAsync(requestId, paymentType, ct);
        }

        public async Task<(bool ok, string message)> ProcessPaidAsync(
            int orderRequestId,
            long orderCode,
            long amount,
            string? paymentLinkId,
            string? transactionId,
            string rawJson,
            int? estimateIdFromQuery,
            int? quoteIdFromQuery,
            CancellationToken ct = default)
        {
            var existingPayment = await _paymentRepo.GetByOrderCodeAsync(orderCode, ct);
            var paymentType = existingPayment?.payment_type ?? "Deposit";

            if (string.Equals(paymentType, "Remaining", StringComparison.OrdinalIgnoreCase))
            {

                return await ProcessRemainingPaidAsync(
                    orderCode,
                    amount,
                    paymentLinkId,
                    transactionId,
                    rawJson,
                    ct);
            }

            return await ProcessDepositPaidAsync(
                orderRequestId,
                orderCode,
                amount,
                paymentLinkId,
                transactionId,
                rawJson,
                estimateIdFromQuery,
                quoteIdFromQuery,
                ct);
        }

        private static bool IsPayableStatus(string? status)
        {
            return string.Equals(status, "Verified", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Waiting", StringComparison.OrdinalIgnoreCase);
        }

        private static (bool ok, string message) ValidateQuotePaymentWindow(order_request req, DateTime now)
        {
            if (!IsPayableStatus(req.process_status))
                return (false, "Only request with process_status is verified or waiting can start payment");

            if (!req.quote_expires_at.HasValue)
                return (false, "Quote expiry time has not been initialized");

            if (now > req.quote_expires_at.Value)
                return (false, $"Quote expired at {req.quote_expires_at:yyyy-MM-dd HH:mm:ss}");

            return (true, "");
        }

        private sealed record DepositPaidOutcome(
            bool ok,
            string message,
            bool shouldSendPaidEmail,
            decimal? paidAmount);

        private async Task<(bool ok, string message)> ProcessDepositPaidAsync(
    int orderRequestId,
    long orderCode,
    long amount,
    string? paymentLinkId,
    string? transactionId,
    string rawJson,
    int? estimateIdFromQuery,
    int? quoteIdFromQuery,
    CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();

            var outcome = await _paymentRepo.ExecuteInTransactionAsync<DepositPaidOutcome>(async txCt =>
            {
                var req = await _paymentRepo.GetRequestForPaymentAsync(orderRequestId, txCt);

                if (req == null)
                    return (new DepositPaidOutcome(false, $"order_request_id={orderRequestId} not found", false, null), true);

                if (string.Equals(req.process_status, "Rejected", StringComparison.OrdinalIgnoreCase))
                {
                    return (new DepositPaidOutcome(false, "Request has been rejected. Cannot finalize payment.", false, null), true);
                }

                var alreadyLightAccepted =
                    string.Equals(req.process_status, "Accepted", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(req.process_status, "Paid", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(req.process_status, "Completed", StringComparison.OrdinalIgnoreCase);

                if (!alreadyLightAccepted)
                {
                    var validation = ValidateQuotePaymentWindow(req, now);
                    if (!validation.ok)
                    {
                        return (new DepositPaidOutcome(false, validation.message, false, null), true);
                    }
                }

                var paymentBefore = await _paymentRepo.GetPayOsPaymentByOrderCodeAsync(orderCode, txCt);


                var shouldSendPaidEmail = paymentBefore == null ||
                                          !string.Equals(paymentBefore.status, "PAID", StringComparison.OrdinalIgnoreCase);

                var currentPayment = await _paymentRepo.GetLatestPayOsPaymentByOrderCodeAsync(orderCode, txCt);

                var resolvedEstimateId =
                    (currentPayment?.estimate_id).GetValueOrDefault() > 0
                        ? currentPayment!.estimate_id!.Value
                        : (estimateIdFromQuery.GetValueOrDefault() > 0 ? estimateIdFromQuery!.Value : 0);

                if (resolvedEstimateId <= 0)
                {
                    return (new DepositPaidOutcome(false, "Cannot resolve estimate_id for this payment/order_code", shouldSendPaidEmail, null), true);
                }

                var resolvedQuoteId =
                    (currentPayment?.quote_id).GetValueOrDefault() > 0
                        ? currentPayment!.quote_id!.Value
                        : (quoteIdFromQuery.GetValueOrDefault() > 0 ? quoteIdFromQuery!.Value : 0);

                if (resolvedQuoteId <= 0)
                {
                    resolvedQuoteId = await _paymentRepo.GetQuoteIdByRequestAndEstimateAsync(
                        orderRequestId,
                        resolvedEstimateId,
                        txCt) ?? 0;
                }

                var est = await _paymentRepo.GetEstimateWithTrackingForPaymentAsync(
                    resolvedEstimateId,
                    orderRequestId,
                    txCt);

                if (est == null)
                {
                    return (new DepositPaidOutcome(false, "Cost estimate not found for paid payment", shouldSendPaidEmail, null), true);
                }

                var wasAccepted =
                    string.Equals(req.process_status, "Accepted", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(req.process_status, "Paid", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(req.process_status, "Completed", StringComparison.OrdinalIgnoreCase);

                if (!wasAccepted)
                    req.process_status = "Accepted";

                if (req.accepted_estimate_id == null)
                    req.accepted_estimate_id = resolvedEstimateId;
                else if (req.accepted_estimate_id != resolvedEstimateId)
                {
                    return (new DepositPaidOutcome(false, "Request already accepted with a different estimate.", shouldSendPaidEmail, null), true);
                }

                if (resolvedQuoteId > 0)
                    req.quote_id = resolvedQuoteId;

                await _paymentRepo.SaveChangesAsync(ct);

                decimal actualDepositAmount = (currentPayment?.amount).GetValueOrDefault() > 0 ? currentPayment!.amount : PaymentAmountHelper.GetDepositAmount(est);

                await UpsertPaidPaymentRowAsync(
                    orderRequestId: orderRequestId,
                    orderCode: orderCode,
                    actualAmount: actualDepositAmount,
                    paymentLinkId: paymentLinkId,
                    transactionId: transactionId,
                    rawJson: rawJson,
                    estimateIdFromQuery: resolvedEstimateId,
                    quoteIdFromQuery: resolvedQuoteId > 0 ? resolvedQuoteId : null,
                    paymentType: "Deposit",
                    ct: txCt);

                var paidPayment = await _paymentRepo.GetLatestPayOsPaymentForUpdateAsync(orderCode, txCt);

                if (paidPayment == null)
                {
                    return (new DepositPaidOutcome(false, "Payment row not found", shouldSendPaidEmail, null), true);
                }

                if (!string.Equals(paidPayment.status, "PAID", StringComparison.OrdinalIgnoreCase))
                {
                    return (new DepositPaidOutcome(false, $"Payment status was not updated to PAID. Current status = {paidPayment.status}", shouldSendPaidEmail, null), true);
                }

                await _paymentRepo.ResetOtherEstimatesActiveAsync(orderRequestId, resolvedEstimateId, txCt);

                if (resolvedQuoteId > 0)
                {
                    await _paymentRepo.UpdateQuoteStatusesForRequestAsync(orderRequestId, resolvedQuoteId, txCt);
                }

                if (!req.order_id.HasValue)
                {
                    var convert = await _requestService.ConvertToOrderInCurrentTransactionAsync(orderRequestId);
                    if (!convert.Success || !convert.OrderId.HasValue)
                    {
                        return (new DepositPaidOutcome(false, convert.Message ?? "Convert to order failed", shouldSendPaidEmail, null), true);
                    }

                    req.order_id = convert.OrderId.Value;
                }

                if (req.order_id.HasValue)
                {
                    var ord = await _paymentRepo.GetOrderForPaymentAsync(req.order_id.Value, txCt);
                    if (ord == null)
                    {
                        return (new DepositPaidOutcome(false, "Order not found", shouldSendPaidEmail, null), true);
                    }

                    ord.payment_status = "Deposited";

                    if (!ord.layout_confirmed &&
                        string.IsNullOrWhiteSpace(ord.status))
                    {
                        ord.status = "LayoutPending";
                    }
                }

                await _paymentRepo.SaveChangesAsync(ct);

                return (new DepositPaidOutcome(true, "Deposit payment recorded successfully. Request is Accepted.", shouldSendPaidEmail, paidPayment.amount), false);
            });

            if (!outcome.ok)
                return (outcome.ok, outcome.message);

            await TryGenerateAndPersistReceiptAsync(
                orderCode,
                PaymentTypes.Deposit,
                ct,
                payosRawJson: rawJson,
                forceGenerateWhenPayOsPaid: PayOsRawIndicatesPaid(rawJson));

            if (outcome.shouldSendPaidEmail)
            {
                try
                {
                    var paidAmount = outcome.paidAmount ?? 0m;
                    await _dealService.NotifyConsultantPaidAsync(orderRequestId, paidAmount, now);
                    await _dealService.NotifyCustomerPaidAsync(orderRequestId, paidAmount, now);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Send paid email failed. RequestId={RequestId}, OrderCode={OrderCode}",
                        orderRequestId, orderCode);
                }
            }

            return (outcome.ok, outcome.message);
        }

        private async Task<cost_estimate?> ResolveEstimateForPaymentAsync(
    order_request req,
    int? estimateId,
    CancellationToken ct = default)
        {
            if (estimateId.HasValue && estimateId.Value > 0)
            {
                var byPaymentEstimate = await _paymentRepo.GetEstimateForPaymentAsync(
                    estimateId.Value,
                    req.order_request_id,
                    ct);

                if (byPaymentEstimate != null)
                    return byPaymentEstimate;
            }

            if (req.accepted_estimate_id.HasValue && req.accepted_estimate_id.Value > 0)
            {
                var accepted = await _paymentRepo.GetEstimateForPaymentAsync(
                    req.accepted_estimate_id.Value,
                    req.order_request_id,
                    ct);

                if (accepted != null)
                    return accepted;
            }

            return await _paymentRepo.GetLatestEstimateForPaymentAsync(req.order_request_id, ct);
        }

        private sealed record RemainingPaidOutcome(
            bool ok,
            string message,
            int? orderId,
            decimal amount);

        private async Task<(bool ok, string message)> ProcessRemainingPaidAsync(
    long orderCode,
    long amount,
    string? paymentLinkId,
    string? transactionId,
    string rawJson,
    CancellationToken ct)
        {

            var now = AppTime.NowVnUnspecified();

            var outcome = await _paymentRepo.ExecuteInTransactionAsync(async txCt =>
            {
                var existing = await _paymentRepo.GetPayOsPaymentByOrderCodeAsync(orderCode, txCt);

                if (existing == null)
                    return (new RemainingPaidOutcome(false, "Remaining payment row not found", null, 0m), true);

                var req = await _requestService.GetRequestForUpdateAsync(existing.order_request_id, txCt);
                if (req == null)
                    return (new RemainingPaidOutcome(false, "Order request not found for remaining payment", null, 0m), true);

                if (!req.order_id.HasValue)
                    return (new RemainingPaidOutcome(false, "Order has not been created for remaining payment", null, 0m), true);

                var est = await ResolveEstimateForPaymentAsync(req, existing.estimate_id, txCt);
                if (est == null)
                    return (new RemainingPaidOutcome(false, "Accepted estimate not found for remaining payment", null, 0m), true);

                var ord = await _paymentRepo.GetOrderForPaymentAsync(req.order_id.Value, txCt);

                if (ord == null)
                    return (new RemainingPaidOutcome(false, "Order not found for remaining payment", null, 0m), true);

                var prod = await _paymentRepo.GetLatestProductionForPaymentAsync(ord.order_id, txCt);

                var actualRemainingAmount = existing.amount > 0
                    ? existing.amount
                    : PaymentAmountHelper.GetRemainingAmount(est);

                req.process_status = "Paid";

                ord.status = "Paid";
                ord.payment_status = "Paid";

                if (prod != null)
                    prod.status = "Paid";

                existing.status = "PAID";
                existing.payment_type = "Remaining";
                existing.paid_at ??= now;
                existing.updated_at = now;

                existing.amount = actualRemainingAmount;

                if (!string.IsNullOrWhiteSpace(paymentLinkId))
                    existing.payos_payment_link_id = paymentLinkId;

                if (!string.IsNullOrWhiteSpace(transactionId))
                    existing.payos_transaction_id = transactionId;

                if (!string.IsNullOrWhiteSpace(rawJson))
                    existing.payos_raw = rawJson;

                await _paymentRepo.SaveChangesAsync(ct);

                return (new RemainingPaidOutcome(true, $"Remaining payment recorded successfully: order_id={ord.order_id}", ord.order_id, actualRemainingAmount), false);
            });

            if (!outcome.ok)
                return (outcome.ok, outcome.message);

            await TryGenerateAndPersistReceiptAsync(
                orderCode,
                PaymentTypes.Remaining,
                ct,
                payosRawJson: rawJson,
                forceGenerateWhenPayOsPaid: PayOsRawIndicatesPaid(rawJson));

            try
            {
                await _dealService.NotifyRemainingPaidAsync(
                    outcome.orderId!.Value,
                    outcome.amount,
                    now,
                    ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Notify remaining paid failed. OrderId={OrderId}, OrderCode={OrderCode}",
                    outcome.orderId,
                    orderCode);
            }

            return (outcome.ok, outcome.message);
        }

        private async Task UpsertPaidPaymentRowAsync(
    int orderRequestId,
    long orderCode,
    decimal actualAmount,
    string? paymentLinkId,
    string? transactionId,
    string rawJson,
    int? estimateIdFromQuery,
    int? quoteIdFromQuery,
    string paymentType,
    CancellationToken ct)
        {
            var now = AppTime.NowVnUnspecified();

            var existing = await _paymentRepo.GetPayOsPaymentTrackedByOrderCodeAsync(orderCode, ct);

            if (existing != null)
            {
                existing.status = "PAID";
                existing.payment_type = paymentType;
                existing.paid_at ??= now;

                if (actualAmount > 0)
                    existing.amount = actualAmount;

                if (!string.IsNullOrWhiteSpace(paymentLinkId))
                    existing.payos_payment_link_id = paymentLinkId;

                if (!string.IsNullOrWhiteSpace(transactionId))
                    existing.payos_transaction_id = transactionId;

                if (!string.IsNullOrWhiteSpace(rawJson))
                    existing.payos_raw = rawJson;

                if ((existing.estimate_id == null || existing.estimate_id <= 0) &&
                    estimateIdFromQuery.HasValue && estimateIdFromQuery.Value > 0)
                {
                    existing.estimate_id = estimateIdFromQuery.Value;
                }

                if ((existing.quote_id == null || existing.quote_id <= 0) &&
                    quoteIdFromQuery.HasValue && quoteIdFromQuery.Value > 0)
                {
                    existing.quote_id = quoteIdFromQuery.Value;
                }

                existing.updated_at = now;

                await _paymentRepo.SaveChangesAsync(ct);
                return;
            }

            var newPayment = new payment
            {
                order_request_id = orderRequestId,
                provider = "PAYOS",
                payment_type = paymentType,
                order_code = orderCode,
                amount = actualAmount,
                currency = "VND",
                status = "PAID",
                estimate_id = (estimateIdFromQuery.HasValue && estimateIdFromQuery.Value > 0)
                    ? estimateIdFromQuery.Value
                    : (int?)null,
                quote_id = (quoteIdFromQuery.HasValue && quoteIdFromQuery.Value > 0)
                    ? quoteIdFromQuery.Value
                    : (int?)null,
                paid_at = now,
                payos_payment_link_id = paymentLinkId,
                payos_transaction_id = transactionId,
                payos_raw = rawJson,
                created_at = now,
                updated_at = now
            };

            await _paymentRepo.AddAsync(newPayment, ct);
            await _paymentRepo.SaveChangesAsync(ct);
        }

        public async Task<PaymentReceiptResponseDto?> GetReceiptByOrderCodeAsync(long orderCode, CancellationToken ct = default)
        {
            if (orderCode <= 0)
                return null;

            var loaded = await LoadTrackedPaymentAndResolveReceiptStatusAsync(
    orderCode,
    payosRawJson: null,
    forceGenerateWhenPayOsPaid: false,
    ct: ct);

            if (loaded == null)
                return null;

            var payment = loaded.Value.Payment;
            var receiptStatus = loaded.Value.ReceiptStatus;

            if (!receiptStatus.is_paid)
                return null;

            /*
             * Đến đây nếu PayOS live trả PAID/SUCCESS,
             * payment.status trong DB đã được sync thành PAID.
             */

            if (!payment.paid_at.HasValue)
                payment.paid_at = receiptStatus.paid_at;

            if (receiptStatus.amount.HasValue && receiptStatus.amount.Value > 0)
                payment.amount = receiptStatus.amount.Value;

            var req = await _paymentRepo.GetRequestWithTrackingForPaymentAsync(payment.order_request_id, ct);

            if (req == null)
                return null;

            order? ord = null;
            if (req.order_id.HasValue && req.order_id.Value > 0)
            {
                ord = await _paymentRepo.GetOrderForPaymentAsync(req.order_id.Value, ct);
            }

            int? resolvedEstimateId = payment.estimate_id ?? req.accepted_estimate_id;
            if ((!resolvedEstimateId.HasValue || resolvedEstimateId.Value <= 0) && req.order_request_id > 0)
            {
                resolvedEstimateId = await _paymentRepo.GetLatestEstimateIdForRequestAsync(req.order_request_id, ct);
            }

            cost_estimate? est = null;
            if (resolvedEstimateId.HasValue && resolvedEstimateId.Value > 0)
            {
                est = await _paymentRepo.GetEstimateByIdForPaymentAsync(resolvedEstimateId.Value, ct);
            }

            int? resolvedQuoteId = payment.quote_id ?? req.quote_id;

            var paidPayments = await _paymentRepo.GetPaidOrSuccessPaymentsByRequestIdAsync(payment.order_request_id, ct);

            static DateTime GetSortTime(payment x)
            {
                DateTime? value = x.paid_at;

                if (!value.HasValue)
                    value = x.updated_at;

                if (!value.HasValue)
                    value = x.created_at;

                return value ?? DateTime.MinValue;
            }

            var orderedPaidPayments = paidPayments
                .OrderBy(GetSortTime)
                .ThenBy(x => x.payment_id)
                .ToList();

            decimal paidBeforeThisReceipt = 0m;
            foreach (var item in orderedPaidPayments)
            {
                if (item.payment_id == payment.payment_id)
                    break;

                paidBeforeThisReceipt += item.amount;
            }

            var amountReceived = payment.amount;
            var cumulativePaid = paidBeforeThisReceipt + amountReceived;

            var totalOrderValue = est?.final_total_cost
                                  ?? ord?.total_amount
                                  ?? amountReceived;

            var depositRequired = est?.deposit_amount ?? 0m;

            var remainingAfterThisReceipt = totalOrderValue - cumulativePaid;
            if (remainingAfterThisReceipt < 0)
                remainingAfterThisReceipt = 0m;

            var paymentTypeDisplay = string.Equals(payment.payment_type, PaymentTypes.Remaining, StringComparison.OrdinalIgnoreCase)
                ? "Thanh toán phần còn lại"
                : "Thanh toán tiền đặt cọc";

            var orderDisplayCode = !string.IsNullOrWhiteSpace(ord?.code)
                ? ord!.code
                : $"AM{req.order_request_id:D6}";

            var receiptDate = payment.paid_at ?? receiptStatus.paid_at;
            var receiptNo = $"PT-{receiptDate:yyyyMMdd}-{payment.payment_id:D6}";

            var receiptContent = string.Equals(payment.payment_type, PaymentTypes.Remaining, StringComparison.OrdinalIgnoreCase)
                ? $"Thu tiền thanh toán phần còn lại của đơn hàng {orderDisplayCode}"
                : $"Thu tiền đặt cọc của đơn hàng {orderDisplayCode}";

            var collectedBy = !string.IsNullOrWhiteSpace(req.assign_name)
                ? req.assign_name
                : "Hệ thống AMMS";

            var dto = new PaymentReceiptResponseDto
            {
                company_info = BuildReceiptCompanyInfo(),

                receipt_no = receiptNo,
                receipt_date = receiptDate,
                payment_id = payment.payment_id,
                provider = payment.provider,
                payment_type = payment.payment_type ?? "",
                payment_type_display = paymentTypeDisplay,
                payment_status = receiptStatus.status,
                currency = payment.currency,
                payos_order_code = payment.order_code,
                payos_payment_link_id = payment.payos_payment_link_id,
                payos_transaction_id = payment.payos_transaction_id,

                order_request_id = req.order_request_id,
                order_id = req.order_id,
                business_order_code = ord?.code,
                quote_id = resolvedQuoteId,
                estimate_id = resolvedEstimateId,

                customer_name = req.customer_name,
                customer_phone = req.customer_phone,
                customer_email = req.customer_email,
                customer_address = req.detail_address,

                product_name = req.product_name,
                quantity = req.quantity,

                receipt_content = receiptContent,
                collected_by = collectedBy,
                note = string.Equals(payment.payment_type, PaymentTypes.Remaining, StringComparison.OrdinalIgnoreCase)
                    ? "Phiếu thu thanh toán phần còn lại"
                    : "Phiếu thu thanh toán tiền đặt cọc",

                total_order_value = totalOrderValue,
                deposit_required = depositRequired,
                amount_received = amountReceived,
                amount_received_in_words = VietnameseMoneyTextHelper.ToVietnameseText(amountReceived),
                paid_before_this_receipt = paidBeforeThisReceipt,
                cumulative_paid = cumulativePaid,
                remaining_after_this_receipt = remainingAfterThisReceipt
            };

            return dto;
        }

        private PaymentReceiptCompanyDto BuildReceiptCompanyInfo()
        {
            return new PaymentReceiptCompanyDto
            {
                company_name = _config["Receipt:CompanyName"] ?? "CÔNG TY TNHH THƯƠNG MẠI DỊCH VỤ IN BAO BÌ ĐẠI PHÚC HẢI",
                address = _config["Receipt:Address"] ?? "Số 75 Nguyễn Công Trứ, Phường Lê Chân, Thành phố Hải Phòng, Việt Nam",
                phone = _config["Receipt:Phone"] ?? "02253250855",
                email = _config["Receipt:Email"] ?? "amms.printing@gmail.com",
                tax_code = _config["Receipt:TaxCode"] ?? "0201173299",
                bank_account = _config["Receipt:BankAccount"] ?? "123456789",
                bank_name = _config["Receipt:BankName"] ?? "BIDV - CN TP.HCM"
            };
        }

        public async Task<(byte[] FileBytes, string FileName, string ContentType)?> GenerateReceiptPdfByOrderCodeAsync(
    long orderCode,
    CancellationToken ct = default)
        {
            if (orderCode <= 0)
                return null;

            var loaded = await LoadTrackedPaymentAndResolveReceiptStatusAsync(
    orderCode,
    payosRawJson: null,
    forceGenerateWhenPayOsPaid: false,
    ct: ct);

            if (loaded == null)
                return null;

            var payment = loaded.Value.Payment;
            var receiptStatus = loaded.Value.ReceiptStatus;

            if (!receiptStatus.is_paid)
                return null;

            /*
             * Sau dòng này:
             * - Nếu PayOS live trả PAID/SUCCESS thì đã sync payments.status = PAID.
             * - PDF sẽ được tạo dựa trên trạng thái live PayOS.
             */

            if (!payment.paid_at.HasValue)
                payment.paid_at = receiptStatus.paid_at;

            if (receiptStatus.amount.HasValue && receiptStatus.amount.Value > 0)
                payment.amount = receiptStatus.amount.Value;

            if (string.IsNullOrWhiteSpace(payment.payos_raw) &&
                !string.IsNullOrWhiteSpace(receiptStatus.payos_raw))
            {
                payment.payos_raw = receiptStatus.payos_raw;
            }

            if (string.IsNullOrWhiteSpace(payment.payos_payment_link_id) &&
                !string.IsNullOrWhiteSpace(receiptStatus.payment_link_id))
            {
                payment.payos_payment_link_id = receiptStatus.payment_link_id;
            }

            if (string.IsNullOrWhiteSpace(payment.payos_transaction_id) &&
                !string.IsNullOrWhiteSpace(receiptStatus.transaction_id))
            {
                payment.payos_transaction_id = receiptStatus.transaction_id;
            }

            var request = await _paymentRepo.GetRequestWithTrackingForPaymentAsync(payment.order_request_id, ct);

            if (request == null)
                throw new InvalidOperationException("Order request not found.");

            order? order = null;
            if (request.order_id.HasValue && request.order_id.Value > 0)
            {
                order = await _paymentRepo.GetOrderForPaymentAsync(request.order_id.Value, ct);
            }

            int? resolvedEstimateId = payment.estimate_id ?? request.accepted_estimate_id;
            cost_estimate? estimate = null;

            if (resolvedEstimateId.HasValue && resolvedEstimateId.Value > 0)
            {
                estimate = await _paymentRepo.GetEstimateByIdForPaymentAsync(resolvedEstimateId.Value, ct);
            }

            if (estimate == null)
            {
                estimate = await _paymentRepo.GetLatestEstimateForPaymentAsync(request.order_request_id, ct);
            }

            var allPaidPayments = await _paymentRepo.GetPaidOrSuccessPaymentsByRequestIdAsync(request.order_request_id, ct);

            static DateTime GetSortTime(payment x)
            {
                DateTime? value = x.paid_at;

                if (!value.HasValue)
                    value = x.updated_at;

                if (!value.HasValue)
                    value = x.created_at;

                return value ?? DateTime.MinValue;
            }

            var orderedPaidPayments = allPaidPayments
                .OrderBy(GetSortTime)
                .ThenBy(x => x.payment_id)
                .ToList();

            decimal paidBeforeThisReceipt = 0m;
            foreach (var item in orderedPaidPayments)
            {
                if (item.payment_id == payment.payment_id)
                    break;

                paidBeforeThisReceipt += item.amount;
            }

            var totalOrderValue = estimate?.final_total_cost
                                  ?? order?.total_amount
                                  ?? payment.amount;

            var cumulativePaid = paidBeforeThisReceipt + payment.amount;
            var remainingAfterThisReceipt = totalOrderValue - cumulativePaid;
            if (remainingAfterThisReceipt < 0m)
                remainingAfterThisReceipt = 0m;

            var consultantName = string.IsNullOrWhiteSpace(request.assign_name)
                ? "Tư vấn viên lập phiếu"
                : request.assign_name.Trim();

            var receiptDate = payment.paid_at ?? receiptStatus.paid_at;
            var receiptNo = $"PT-{receiptDate:yyyyMMdd}-{payment.payment_id:D6}";

            var company = new ReceiptCompanyInfo
            {
                CompanyName = _config["Receipt:CompanyName"] ?? "CÔNG TY TNHH THƯƠNG MẠI DỊCH VỤ IN BAO BÌ ĐẠI PHÚC HẢI",
                Address = _config["Receipt:Address"] ?? "",
                Phone = _config["Receipt:Phone"] ?? "",
                Email = _config["Receipt:Email"] ?? "",
                TaxCode = _config["Receipt:TaxCode"] ?? "",
                BankAccount = _config["Receipt:BankAccount"] ?? "",
                BankName = _config["Receipt:BankName"] ?? ""
            };

            var placeholders = PaymentReceiptPlaceholderHelper.BuildPlaceholders(
                request,
                payment,
                order,
                estimate,
                company,
                receiptDate,
                receiptNo,
                consultantName,
                paidBeforeThisReceipt,
                remainingAfterThisReceipt);

            // Tạo PDF
            var generatedPdfBytes = PaymentReceiptPdfHelper.GeneratePdf(placeholders);

            var fileName = $"phieu-thu-{payment.order_code}.pdf";
            var contentType = "application/pdf";

            return (generatedPdfBytes, fileName, contentType);
        }

       
        private static bool IsSuccessfulPaymentStatus(string? status)
        {
            var st = (status ?? "").Trim().ToUpperInvariant();

            return st is "PAID" or "SUCCESS";
        }

        private static bool IsPaidStatusFromText(string? status)
        {
            var st = (status ?? "").Trim().ToUpperInvariant();

            return st is "PAID" or "SUCCESS";
        }

        private static bool PayOsRawIndicatesPaid(string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
                return false;

            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var root = doc.RootElement;

                if (root.TryGetProperty("data", out var dataNode))
                {
                    var dataStatus = dataNode.TryGetProperty("status", out var st)
                        ? st.GetString()
                        : null;

                    var dataCode = dataNode.TryGetProperty("code", out var dc)
                        ? dc.GetString()
                        : null;

                    var dataDesc = dataNode.TryGetProperty("desc", out var dd)
                        ? dd.GetString()
                        : null;

                    if (IsPaidStatusFromText(dataStatus))
                        return true;

                    if (string.Equals(dataCode, "00", StringComparison.OrdinalIgnoreCase))
                        return true;

                    if (!string.IsNullOrWhiteSpace(dataDesc) &&
                        dataDesc.Contains("thành công", StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                var rootStatus = root.TryGetProperty("status", out var rs)
                    ? rs.GetString()
                    : null;

                if (IsPaidStatusFromText(rootStatus))
                    return true;

                var rootCode = root.TryGetProperty("code", out var rc)
                    ? rc.GetString()
                    : null;

                var rootSuccess = root.TryGetProperty("success", out var s)
                                  && s.ValueKind == JsonValueKind.True;

                if (rootSuccess && string.Equals(rootCode, "00", StringComparison.OrdinalIgnoreCase))
                    return true;

                return false;
            }
            catch
            {
                return false;
            }
        }

        private async Task TryGenerateAndPersistReceiptAsync(
    long orderCode,
    string paymentType,
    CancellationToken ct = default,
    string? payosRawJson = null,
    bool forceGenerateWhenPayOsPaid = false)
        {
            try
            {
                var loaded = await LoadTrackedPaymentAndResolveReceiptStatusAsync(
    orderCode,
    payosRawJson,
    forceGenerateWhenPayOsPaid,
    ct);

                if (loaded == null)
                    return;

                var payment = loaded.Value.Payment;
                var receiptStatus = loaded.Value.ReceiptStatus;

                if (!receiptStatus.is_paid)
                    return;

                var request = await _paymentRepo.GetRequestWithTrackingForPaymentAsync(payment.order_request_id, ct);

                if (request == null)
                    return;

                var generated = await GenerateReceiptPdfByOrderCodeAsync(orderCode, ct);

                if (generated == null)
                    return;

                var extension = Path.GetExtension(generated.Value.FileName);

                if (string.IsNullOrWhiteSpace(extension))
                    extension = ".pdf";

                if (!string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase))
                    extension = ".pdf";

                var normalizedPaymentType = string.Equals(
                    paymentType,
                    PaymentTypes.Remaining,
                    StringComparison.OrdinalIgnoreCase)
                    ? PaymentTypes.Remaining
                    : PaymentTypes.Deposit;

                var fileName = normalizedPaymentType == PaymentTypes.Remaining
                    ? $"phieu-thu-con-lai-AM{request.order_request_id:D6}{extension}"
                    : $"phieu-thu-dat-coc-AM{request.order_request_id:D6}{extension}";

                var publicId = normalizedPaymentType == PaymentTypes.Remaining
                    ? $"receipts/request_{request.order_request_id}/remaining_receipt"
                    : $"receipts/request_{request.order_request_id}/deposit_receipt";

                await using var ms = new MemoryStream(generated.Value.FileBytes);

                var url = await _cloudinaryStorage.UploadRawWithPublicIdAsync(
                    ms,
                    fileName,
                    generated.Value.ContentType,
                    publicId);

                if (normalizedPaymentType == PaymentTypes.Remaining)
                    request.remaining_receipt_path = url;
                else
                    request.deposit_receipt_path = url;

                await _paymentRepo.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Auto generate/save payment receipt failed. OrderCode={OrderCode}, PaymentType={PaymentType}",
                    orderCode,
                    paymentType);
            }
        }

        private static DateTime ResolveReceiptPaidAt(payment payment)
        {
            DateTime? resolved = payment.paid_at;

            if (!resolved.HasValue)
                resolved = payment.updated_at;

            if (!resolved.HasValue)
                resolved = payment.created_at;

            return resolved ?? AppTime.NowVnUnspecified();
        }

        private async Task<ReceiptPaymentStatusContext> ResolveReceiptPaymentStatusAsync(
    payment payment,
    string? payosRawJson = null,
    bool forceGenerateWhenPayOsPaid = false,
    CancellationToken ct = default)
        {
            /*
             * Ưu tiên số 1: gọi live trực tiếp từ PayOS.
             * Nếu PayOS trả PAID/SUCCESS thì lấy đó làm căn cứ tạo phiếu thu.
             */
            PayOsResultDto? liveInfo = null;
            var liveChecked = false;
            var livePaid = false;

            try
            {
                liveInfo = await _payOs.GetPaymentLinkInformationAsync(
                    payment.order_code,
                    ct);

                liveChecked = true;
                livePaid = IsSuccessfulPaymentStatus(liveInfo?.status);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Cannot verify PayOS live status before receipt generation. OrderCode={OrderCode}",
                    payment.order_code);
            }

            /*
             * Fallback:
             * - payosRawJson: raw vừa truyền từ webhook/return.
             * - payment.payos_raw: raw đã lưu trong DB.
             * - payment.status: status đã lưu trong tbl payments.
             */
            var rawPaid =
                forceGenerateWhenPayOsPaid ||
                PayOsRawIndicatesPaid(payosRawJson) ||
                PayOsRawIndicatesPaid(payment.payos_raw);

            var dbPaid = IsSuccessfulPaymentStatus(payment.status);

            /*
             * Mặc định: ưu tiên live PayOS.
             * Nếu live PAID => paid.
             * Nếu live lỗi/chưa có hoặc raw/db đã PAID => vẫn cho tạo phiếu thu để không gãy flow cũ.
             */
            var isPaid = livePaid || rawPaid || dbPaid;

            /*
             * Status hiển thị/đồng bộ:
             * - Nếu live PayOS paid => lấy live status.
             * - Nếu raw paid => PAID.
             * - Nếu DB paid => lấy DB status.
             * - Nếu chưa paid => ưu tiên live status nếu có, không thì DB status.
             */
            var liveStatus = liveInfo?.status;

            var resolvedStatus =
                livePaid ? liveStatus ?? "PAID" :
                rawPaid ? "PAID" :
                dbPaid ? payment.status ?? "PAID" :
                !string.IsNullOrWhiteSpace(liveStatus) ? liveStatus :
                payment.status ?? "PENDING";

            decimal? resolvedAmount = null;

            /*
             * Ưu tiên amount trong DB vì đây là amount business thực tế.
             * PayOS amount có thể là amount gateway/test.
             */
            if (payment.amount > 0)
                resolvedAmount = payment.amount;
            else if (liveInfo?.amount.HasValue == true && liveInfo.amount.Value > 0)
                resolvedAmount = liveInfo.amount.Value;

            return new ReceiptPaymentStatusContext
            {
                is_paid = isPaid,
                status = CanonicalReceiptPaidStatus(resolvedStatus),
                paid_at = ResolveReceiptPaidAt(payment),
                amount = resolvedAmount,

                /*
                 * Ưu tiên raw/link/transaction live từ PayOS.
                 */
                payos_raw = liveInfo?.raw_json ?? payosRawJson ?? payment.payos_raw,
                payment_link_id = liveInfo?.payment_link_id ?? payment.payos_payment_link_id,
                transaction_id = liveInfo?.transaction_id ?? payment.payos_transaction_id
            };
        }

        private static string CanonicalReceiptPaidStatus(string? status)
        {
            var st = (status ?? "").Trim().ToUpperInvariant();

            return st switch
            {
                "SUCCESS" => "PAID",
                "PAID" => "PAID",
                "" => "PENDING",
                _ => st
            };
        }

        private static void SyncTrackedPaymentFromReceiptStatus(
            payment payment,
            ReceiptPaymentStatusContext receiptStatus)
        {
            if (payment == null || receiptStatus == null)
                return;

            if (!receiptStatus.is_paid)
                return;

            payment.status = CanonicalReceiptPaidStatus(receiptStatus.status);
            payment.paid_at ??= receiptStatus.paid_at;
            payment.updated_at = AppTime.NowVnUnspecified();

            /*
             * Không overwrite amount nếu DB đã có amount,
             * vì DB đang lưu amount thực tế theo hệ thống.
             * PayOS live amount có thể là gateway amount nếu bạn đang scale/test amount.
             */
            if (payment.amount <= 0 && receiptStatus.amount.HasValue && receiptStatus.amount.Value > 0)
                payment.amount = receiptStatus.amount.Value;

            if (string.IsNullOrWhiteSpace(payment.payos_raw) &&
                !string.IsNullOrWhiteSpace(receiptStatus.payos_raw))
            {
                payment.payos_raw = receiptStatus.payos_raw;
            }

            if (string.IsNullOrWhiteSpace(payment.payos_payment_link_id) &&
                !string.IsNullOrWhiteSpace(receiptStatus.payment_link_id))
            {
                payment.payos_payment_link_id = receiptStatus.payment_link_id;
            }

            if (string.IsNullOrWhiteSpace(payment.payos_transaction_id) &&
                !string.IsNullOrWhiteSpace(receiptStatus.transaction_id))
            {
                payment.payos_transaction_id = receiptStatus.transaction_id;
            }
        }

        private async Task<(payment Payment, ReceiptPaymentStatusContext ReceiptStatus)?>
            LoadTrackedPaymentAndResolveReceiptStatusAsync(
                long orderCode,
                string? payosRawJson = null,
                bool forceGenerateWhenPayOsPaid = false,
                CancellationToken ct = default)
        {
            if (orderCode <= 0)
                return null;

            /*
             * Không dùng AsNoTracking ở đây.
             * Vì nếu PayOS live trả PAID thì ta cần sync lại tbl payments.
             */
           
            var payment = await _paymentRepo.GetLatestPayOsPaymentForUpdateAsync(orderCode, ct);

            if (payment == null)
                return null;

            var receiptStatus = await ResolveReceiptPaymentStatusAsync(
                payment,
                payosRawJson,
                forceGenerateWhenPayOsPaid,
                ct);

            if (receiptStatus.is_paid)
            {
                SyncTrackedPaymentFromReceiptStatus(payment, receiptStatus);
                await _paymentRepo.SaveChangesAsync(ct);
            }

            return (payment, receiptStatus);
        }
        private sealed class ReceiptPaymentStatusContext
        {
            public bool is_paid { get; init; }
            public string status { get; init; } = "PENDING";
            public DateTime paid_at { get; init; }
            public decimal? amount { get; init; }
            public string? payos_raw { get; init; }
            public string? payment_link_id { get; init; }
            public string? transaction_id { get; init; }
        }
    }
}
