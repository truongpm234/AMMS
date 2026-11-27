using AMMS.Application.Helpers;
using AMMS.Application.Interfaces;
using AMMS.Infrastructure.Configurations;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Shared.DTOs.Planning;
using AMMS.Shared.DTOs.Socket;
using AMMS.Shared.Helpers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AMMS.Application.Services
{
    public class ProductionSchedulingService : IProductionSchedulingService
    {
        private readonly IProductionExecutionRepository _productionExecutionRepo;
        private readonly ICostEstimateRepository _estimateRepo;
        private readonly IMachineRepository _machineRepo;
        private readonly ITaskRepository _taskRepo;
        private readonly WorkCalendar _cal;
        private readonly ILogger<ProductionSchedulingService> _logger;
        private readonly SchedulingOptions _opt;
        private readonly IProductionRepository _prodRepo;
        private readonly IHubContext<RealtimeHub> _hub;
        private readonly NotificationService _noti;

        public ProductionSchedulingService(
            IProductionExecutionRepository productionExecutionRepo,
            ICostEstimateRepository estimateRepo,
            IHubContext<RealtimeHub> hub,
            NotificationService noti,
            IProductionRepository prodRepo,
            IProductTypeProcessRepository ptpRepo,
            IMachineRepository machineRepo,
            ITaskRepository taskRepo,
            WorkCalendar cal,
            ILogger<ProductionSchedulingService> logger, IOptions<SchedulingOptions> opt)
        {
            _productionExecutionRepo = productionExecutionRepo;
            _estimateRepo = estimateRepo;
            _machineRepo = machineRepo;
            _taskRepo = taskRepo;
            _cal = cal;
            _logger = logger;
            _opt = opt.Value ?? new SchedulingOptions();
            _prodRepo = prodRepo;
            _noti = noti;
            _hub = hub;
        }

        private async Task<int> GetMinStartWaitMinutesAsync(CancellationToken ct = default)
        {
            var hours = await _productionExecutionRepo.GetMinStartWaitHoursAsync(ct);

            var resolvedHours = hours.HasValue && hours.Value > 0m
                ? hours.Value
                : 24m;

            return Math.Max(24 * 60, (int)Math.Ceiling(resolvedHours * 60m));
        }

        /// <summary>
        /// Nạp trước lịch (ngày lễ / ngày nghỉ) cho toàn bộ horizon lập kế hoạch.
        /// Horizon = từ hôm nay tới delivery_date + biên an toàn, hoặc +90 ngày nếu không có delivery_date.
        /// Chỉ tốn 1 truy vấn DB thay vì 1 truy vấn cho mỗi ngày được kiểm tra.
        /// </summary>
        private async Task PrimeCalendarForPlanningAsync(
            DateTime now,
            PlanningContext ctx,
            CancellationToken ct)
        {
            var from = now.Date;

            var to = ctx.DesiredDeliveryDate.HasValue
                ? ctx.DesiredDeliveryDate.Value.Date.AddDays(14)
                : from.AddDays(90);

            if (to < from)
                to = from.AddDays(90);

            await _cal.PrimeAsync(from, to, ct);
        }

        /// <summary>
        /// Kiểm tra plan có kịp ngày giao hay không và ghi log rõ ràng.
        /// Giúp phát hiện sớm đơn hàng bị trễ do thiếu năng lực máy / lịch nghỉ dày,
        /// thay vì âm thầm ghi planned_end_date vượt delivery_date.
        /// </summary>
        private void LogScheduleFeasibility(
            int orderId,
            PlanningContext ctx,
            PlanBuildResult plan,
            DateTime now)
        {
            var plannedStart = plan.Stages.Min(x => x.PlannedStart);
            var plannedEnd = plan.Stages.Max(x => x.PlannedEnd);

            if (!ctx.DesiredDeliveryDate.HasValue)
            {
                _logger.LogInformation(
                    "ScheduleOrder OK (không có delivery_date). OrderId={OrderId}, Start={Start:yyyy-MM-dd HH:mm}, End={End:yyyy-MM-dd HH:mm}, Stages={Stages}",
                    orderId, plannedStart, plannedEnd, plan.Stages.Count);
                return;
            }

            var deadline = ResolveFinishDeadline(ctx.DesiredDeliveryDate.Value);

            if (plannedEnd <= deadline)
            {
                _logger.LogInformation(
                    "ScheduleOrder OK. OrderId={OrderId}, Start={Start:yyyy-MM-dd HH:mm}, End={End:yyyy-MM-dd HH:mm}, Deadline={Deadline:yyyy-MM-dd HH:mm}, BufferHours={Buffer:F1}",
                    orderId, plannedStart, plannedEnd, deadline,
                    (deadline - plannedEnd).TotalHours);
                return;
            }

            // Trễ hạn -> cảnh báo kèm chẩn đoán để bộ phận sản xuất xử lý (thêm ca / đổi máy / thương lượng ngày giao).
            var lateHours = (plannedEnd - deadline).TotalHours;
            var bottleneck = plan.Stages
                .OrderByDescending(x => (x.PlannedEnd - x.PlannedStart).TotalHours)
                .FirstOrDefault();

            _logger.LogWarning(
                "ScheduleOrder LATE. OrderId={OrderId}, PlannedEnd={PlannedEnd:yyyy-MM-dd HH:mm}, Deadline={Deadline:yyyy-MM-dd HH:mm}, LateHours={LateHours:F1}, Stages={Stages}, Bottleneck={Bottleneck}/{BottleneckMachine} ({BottleneckHours:F1}h). " +
                "Gợi ý: tăng capacity máy bottleneck, thêm ca làm việc, bỏ ngày nghỉ không bắt buộc, hoặc dời ngày giao.",
                orderId, plannedEnd, deadline, lateHours, plan.Stages.Count,
                bottleneck?.ProcessCode, bottleneck?.MachineCode,
                bottleneck == null ? 0 : (bottleneck.PlannedEnd - bottleneck.PlannedStart).TotalHours);

            _ = now;
        }

        private DateTime EnsurePlanStartNotSameDay(
    DateTime now,
    DateTime proposedStart)
        {
            /*
             * Nếu proposedStart vẫn rơi vào ngày tạo / ngày hiện tại,
             * đẩy sang ngày kế tiếp lúc bắt đầu ca làm.
             */
            if (proposedStart.Date <= now.Date)
            {
                return _cal.NormalizeStart(now.Date.AddDays(1));
            }

            return _cal.NormalizeStart(proposedStart);
        }

        public async Task<int> ScheduleOrderAsync(
    int orderId,
    int productTypeId,
    string? productionProcessCsv,
    int? managerId = 3,
    bool isPriority = false,
    CancellationToken ct = default)
        {
            return await _productionExecutionRepo.ExecuteInTransactionAsync(async txCt =>
            {
                try
                {
                    var now = AppTime.NowVnUnspecified();

                    var ctx = await BuildPlanningContextByOrderIdAsync(
                        orderId,
                        productTypeId,
                        productionProcessCsv,
                        ct)
                        ?? throw new InvalidOperationException(
                            $"Cannot build planning context for order {orderId}. productTypeId={productTypeId}, csv={productionProcessCsv}");

                    _logger.LogInformation(
                        "ScheduleOrder start. OrderId={OrderId}, ProductTypeId={ProductTypeId}, RawCsv={RawCsv}, Qty={Qty}, SheetsTotal={SheetsTotal}, SheetsRequired={SheetsRequired}",
                        orderId,
                        productTypeId,
                        ctx.RawProductionProcessCsv,
                        ctx.OrderQty,
                        ctx.SheetsTotal,
                        ctx.SheetsRequired);

                    // Nạp trước lịch làm việc (ngày lễ / ngày nghỉ) 1 lần cho cả khoảng cần lập kế hoạch,
                    // tránh truy vấn DB lặp lại cho từng ngày trong lúc build plan.
                    await PrimeCalendarForPlanningAsync(now, ctx, ct);

                    var plan = await BuildStagePlansAsync(ctx, now, ct);

                    if (plan.Stages.Count == 0)
                    {
                        throw new InvalidOperationException(
                            $"No stage plan generated for order {orderId}. RawCsv={ctx.RawProductionProcessCsv}");
                    }

                    LogScheduleFeasibility(orderId, ctx, plan, now);

                    var prod = await GetOrCreateProductionAsync(
                        orderId,
                        productTypeId,
                        managerId,
                        now);

                    if (prod.created_at == null)
                        prod.created_at = now;

                    prod.is_priority = isPriority;

                    prod.planned_start_date = plan.Stages.Min(x => x.PlannedStart);
                    prod.planned_end_date = plan.Stages.Max(x => x.PlannedEnd);
                    prod.group_process_codes = plan.NormalizedProcessCsv;

                    await _productionExecutionRepo.SaveChangesAsync(ct);

                    var order = await _productionExecutionRepo.GetOrderTrackingAsync(orderId, ct);

                    if (order == null)
                        throw new InvalidOperationException($"Order {orderId} not found when updating production_id");

                    if (order.production_id != prod.prod_id)
                    {
                        order.production_id = prod.prod_id;
                        await _productionExecutionRepo.SaveChangesAsync(ct);
                    }

                    /*
                     * Nếu production mới chỉ là shell Pending, chưa có method,
                     * chỉ lưu planned preview và priority, chưa tạo task.
                     */
                    if (string.IsNullOrWhiteSpace(prod.prod_method))
                    {
                        return prod.prod_id;
                    }

                    var existingTasks = await _productionExecutionRepo.GetTasksTrackingByProdIdAsync(prod.prod_id, ct);

                    if (existingTasks.Count > 0)
                    {
                        _productionExecutionRepo.RemoveTasks(existingTasks);
                        await _productionExecutionRepo.SaveChangesAsync(ct);
                    }

                    var taskRows = plan.Stages
                        .OrderBy(x => x.SeqNum)
                        .ThenBy(x => x.ProcessId)
                        .Select(x => new task
                        {
                            prod_id = prod.prod_id,
                            process_id = x.ProcessId,
                            seq_num = x.SeqNum,
                            name = x.ProcessName,
                            status = "Unassigned",
                            machine = x.MachineCode,
                            input_mode = "MANUAL",
                            planned_start_time = x.PlannedStart,
                            planned_end_time = x.PlannedEnd,
                            reason = "Lập lịch sản xuất tự động."
                        })
                        .ToList();

                    await _productionExecutionRepo.AddTasksAsync(taskRows);

                    prod.status = "Scheduled";
                    prod.actual_start_date = null;
                    prod.end_date = null;

                    order.status = "Scheduled";

                    await _productionExecutionRepo.SaveChangesAsync(ct);

                    return prod.prod_id;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "ScheduleOrderAsync FAILED. OrderId={OrderId}, ProductTypeId={ProductTypeId}, ProductionProcessCsv={ProductionProcessCsv}",
                        orderId,
                        productTypeId,
                        productionProcessCsv);

                    throw;
                }
            });
        }

        public async Task<ProductionSchedulePreviewDto?> PreviewByOrderRequestAsync(int orderRequestId, CancellationToken ct = default)
        {
            var ctx = await BuildPlanningContextByOrderRequestAsync(orderRequestId, ct);
            if (ctx == null) return null;

            var now = AppTime.NowVnUnspecified();
            await PrimeCalendarForPlanningAsync(now, ctx, ct);
            var plan = await BuildStagePlansAsync(ctx, now, ct);

            var estimatedFinish = plan.Stages.Count == 0
                ? now
                : plan.Stages.Max(x => x.PlannedEnd);

            return new ProductionSchedulePreviewDto
            {
                order_request_id = ctx.OrderRequestId,
                desired_delivery_date = ctx.DesiredDeliveryDate,
                estimated_finish_date = estimatedFinish,
                stages = plan.Stages
                    .OrderBy(x => x.SeqNum)
                    .Select(x => new ProductionStagePlanPreviewDto
                    {
                        process_id = x.ProcessId,
                        seq_num = x.SeqNum,
                        process_name = x.ProcessName,
                        process_code = x.ProcessCode,
                        machine_code = x.MachineCode,
                        unit = x.Unit,
                        required_units = x.RequiredUnits,
                        effective_capacity_per_hour = x.EffectiveCapacityPerHour,
                        setup_minutes = x.SetupMinutes,
                        handoff_minutes = x.HandoffMinutes,
                        planned_start_time = x.PlannedStart,
                        planned_end_time = x.PlannedEnd
                    })
                    .ToList()
            };
        }

        public async Task<int> DispatchDueTasksAsync(CancellationToken ct = default)
        {
            await Task.CompletedTask;
            return 0;
        }

        private async Task<production> GetOrCreateProductionAsync(int orderId, int productTypeId, int? managerId, DateTime now)
        {
            var order = await _productionExecutionRepo.GetOrderForUpdateLockedAsync(orderId);

            production? prod = null;

            if (order.production_id.HasValue)
            {
                prod = await _productionExecutionRepo.GetOpenProductionByIdAsync(order.production_id.Value);
            }

            prod ??= await _productionExecutionRepo.GetLatestOpenProductionByOrderIdTrackingAsync(orderId);

            if (prod != null)
                return prod;

            prod = new production
            {
                code = "TMP-PROD",
                order_id = orderId,
                manager_id = managerId,
                status = "Pending",
                product_type_id = productTypeId,
                created_at = now,
                planned_start_date = null,
                actual_start_date = null
            };

            await _productionExecutionRepo.AddProductionAsync(prod);
            await _productionExecutionRepo.SaveChangesAsync();

            prod.code = $"PROD-{prod.prod_id:00000}";
            await _productionExecutionRepo.SaveChangesAsync();

            await _hub.Clients.Group(RealtimeGroups.ByRole("production manager")).SendAsync("production", new { message = $"Lệnh sản xuất {prod.prod_id} đã được lên lịch" });
            await _noti.CreateNotfi(6, $"Lệnh sản xuất {prod.prod_id} đã được lên lịch", null, prod.prod_id, "Inprocessing");

            order.production_id = prod.prod_id;
            await _productionExecutionRepo.SaveChangesAsync();

            return prod;
        }

        private async Task<PlanningContext?> BuildPlanningContextByOrderIdAsync(
    int orderId,
    int productTypeId,
    string? rawProductionProcessCsv,
    CancellationToken ct)
        {
            var row = await _productionExecutionRepo.GetPlanningRowByOrderIdAsync(orderId, ct);

            var prodInfo = await _productionExecutionRepo.GetLatestProductionPlanningInfoAsync(orderId, ct);

            string? subProductProcess = null;

            if (prodInfo?.sub_product_id.HasValue == true)
            {
                subProductProcess = await _productionExecutionRepo.GetSubProductProcessBySubProductIdAsync(prodInfo.sub_product_id.Value, ct);
            }

            if (row == null || !row.order_request_id.HasValue)
                return null;

            var est = await ResolveEstimateAsync(row.order_request_id.Value, row.accepted_estimate_id, ct);

            return new PlanningContext
            {
                OrderId = row.order_id,
                OrderRequestId = row.order_request_id.Value,
                ProductTypeId = productTypeId,
                OrderQty = SafeInt(row.first_item_qty ?? row.request_qty ?? 0, 1),
                SheetsTotal = est?.sheets_total ?? 0,
                SheetsRequired = est?.sheets_required ?? 0,
                NUp = SafeInt(est?.n_up ?? 0, 1),
                NumberOfPlates = row.number_of_plates ?? 0,
                IsOneSideBox = row.is_one_side_box ?? false,
                LengthMm = row.first_item_length ?? row.product_length_mm,
                WidthMm = row.first_item_width ?? row.product_width_mm,
                HeightMm = row.first_item_height ?? row.product_height_mm,
                TotalAreaM2 = est?.total_area_m2 ?? 0m,
                RawProductionProcessCsv =
                    !string.IsNullOrWhiteSpace(rawProductionProcessCsv)
                        ? rawProductionProcessCsv
                        : (!string.IsNullOrWhiteSpace(row.first_item_process)
                            ? row.first_item_process
                            : est?.production_processes),
                DesiredDeliveryDate = row.request_delivery_date ?? row.order_delivery_date ?? est?.desired_delivery_date,
                
                QueueDateTime = row.order_date ?? AppTime.NowVnUnspecified(),
                QueueOrderKey = row.order_id,
                WaveSheetsRequired = est?.wave_sheets_required ?? 0,
                WaveSheetsUsed = est?.wave_sheets_used ?? 0,
                ProductionMethod = prodInfo?.prod_method,
                SubProductProcess = subProductProcess,
                SubProductUsedQty = prodInfo?.sub_product_used_qty ?? 0,
                NvlQty = prodInfo?.nvl_qty ?? 0,
            };
        }

        private async Task<PlanningContext?> BuildPlanningContextByOrderRequestAsync(int orderRequestId, CancellationToken ct)
        {
            var req = await _productionExecutionRepo.GetOrderRequestSchedulingRowAsync(orderRequestId, ct);

            if (req == null) return null;

            var ptCode = (req.product_type ?? "").Trim();
            if (string.IsNullOrWhiteSpace(ptCode))
                return null;

            var productTypeId = await _productionExecutionRepo.GetProductTypeIdByExactCodeAsync(ptCode, ct);

            if (!productTypeId.HasValue)
                return null;

            var est = await ResolveEstimateAsync(orderRequestId, req.accepted_estimate_id, ct);

            return new PlanningContext
            {
                OrderId = null,
                OrderRequestId = orderRequestId,
                ProductTypeId = productTypeId.Value,
                OrderQty = SafeInt(req.quantity ?? 0, 1),
                SheetsTotal = est?.sheets_total ?? 0,
                SheetsRequired = est?.sheets_required ?? 0,
                NUp = SafeInt(est?.n_up ?? 0, 1),
                NumberOfPlates = req.number_of_plates ?? 0,
                IsOneSideBox = req.is_one_side_box ?? false,
                LengthMm = req.product_length_mm,
                WidthMm = req.product_width_mm,
                HeightMm = req.product_height_mm,
                TotalAreaM2 = est?.total_area_m2 ?? 0m,
                RawProductionProcessCsv = est?.production_processes,
                DesiredDeliveryDate = req.delivery_date ?? est?.desired_delivery_date,
                WaveSheetsRequired = est?.wave_sheets_required ?? 0,
                WaveSheetsUsed = est?.wave_sheets_used ?? 0,
                QueueDateTime = req.order_request_date ?? AppTime.NowVnUnspecified(),
                QueueOrderKey = req.order_request_id
            };
        }

        private async Task<cost_estimate?> ResolveEstimateAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct)
        {
            if (acceptedEstimateId.HasValue && acceptedEstimateId.Value > 0)
            {
                var accepted = await _estimateRepo.GetByIdAsync(acceptedEstimateId.Value);

                if (accepted != null && accepted.order_request_id == orderRequestId)
                    return accepted;
            }

            return await _estimateRepo.GetByOrderRequestIdAsync(orderRequestId);
        }

        private async Task<PlanBuildResult> BuildStagePlansAsync(
    PlanningContext ctx,
    DateTime now,
    CancellationToken ct)
        {
            var minStartWaitMinutes = await GetMinStartWaitMinutesAsync(ct);

            var anchor = now.AddMinutes(minStartWaitMinutes);

            /*
             * Không cho plan start cùng ngày xác nhận.
             */
            if (anchor.Date <= now.Date)
                anchor = now.Date.AddDays(1);

            anchor = _cal.NormalizeStart(anchor);

            var processCodes = ParseProcessRouteForScheduling(
                ctx.RawProductionProcessCsv);

            if (processCodes.Count == 0)
            {
                processCodes = await _productionExecutionRepo.GetDefaultProcessCodesByProductTypeAsync(ctx.ProductTypeId, ct);

                processCodes = processCodes
                    .Select(NormScheduleCode)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(FullRouteIndexForScheduling)
                    .ToList();
            }

            var requiredUnits = BuildRequiredUnitsForSingleSchedule(ctx, processCodes);

            var machinePlans = await ProductionMachinePlanHelper.BuildMachinePlanAsync(
                repo: _productionExecutionRepo,
                cal: _cal,
                productTypeId: ctx.ProductTypeId,
                processCodes: processCodes,
                quantity: ctx.OrderQty > 0 ? ctx.OrderQty : 1,
                earliestStart: anchor,
                inMemoryReservations: new List<MachineReservationDto>(),
                requiredUnitsByProcessCode: requiredUnits,
                ct: ct);

            var stages = machinePlans
                .Select(x => new StagePlanDraft
                {
                    ProcessId = x.process_id,
                    SeqNum = x.seq_num,
                    ProcessName = x.process_name,
                    ProcessCode = x.process_code,
                    MachineCode = x.machine_code,
                    MachineEntity = null!,
                    LaneIndex = 0,
                    Unit = "sp",
                    RequiredUnits = x.required_units,
                    EffectiveCapacityPerHour = x.effective_capacity_per_hour,
                    SetupMinutes = 0,
                    HandoffMinutes = 0,
                    PlannedStart = x.planned_start_time,
                    PlannedEnd = x.planned_end_time
                })
                .ToList();

            return new PlanBuildResult
            {
                PlanningAnchor = anchor,
                NormalizedProcessCsv = string.Join(",", processCodes),
                Stages = stages
            };
        }

        private async Task<List<machine>> GetCandidateMachinesAsync(
            product_type_process step,
            Dictionary<string, List<machine>> cache,
            CancellationToken ct)
        {
            var cacheKey = $"STEP::{step.process_id}";
            if (cache.TryGetValue(cacheKey, out var cached))
                return cached;

            List<machine> result;

            if (!string.IsNullOrWhiteSpace(step.machine))
            {
                result = await _productionExecutionRepo.GetActiveMachinesByCodeAsync(step.machine, ct);

                if (result.Count > 0)
                {
                    cache[cacheKey] = result;
                    return result;
                }
            }

            var pcode = ProductionProcessSelectionHelper.Norm(step.process_code);

            if (!string.IsNullOrWhiteSpace(pcode))
            {
                result = await _productionExecutionRepo.GetActiveMachinesByProcessCodeAsync(pcode, ct);

                if (result.Count > 0)
                {
                    cache[cacheKey] = result;
                    return result;
                }
            }

            result = (await _productionExecutionRepo.GetActiveMachinesAsync(ct))
                .Where(x => x.process_name == step.process_name)
                .OrderByDescending(x => x.capacity_per_hour)
                .ThenBy(x => x.machine_code)
                .ToList();

            cache[cacheKey] = result;
            return result;
        }

        private async Task<MachinePoolState> GetOrBuildPoolStateAsync(
    machine m,
    DateTime planningAnchor,
    Dictionary<string, MachinePoolState> cache,
    CancellationToken ct)
        {
            var machineCode = (m.machine_code ?? "").Trim();
            if (string.IsNullOrWhiteSpace(machineCode))
                throw new InvalidOperationException($"Machine code is empty. machine_id={m.machine_id}");

            if (cache.TryGetValue(machineCode, out var existing))
                return existing;

            var laneCount = Math.Max(1, m.quantity);
            var normalizedAnchor = _cal.NormalizeStart(planningAnchor);

            var laneStates = await _machineRepo.GetLaneAvailableTimesAsync(
                machineCode,
                normalizedAnchor,
                ignoreOverdueOrders: true,
                ct);

            var normalizedLaneStates = laneStates.Count > 0
                ? laneStates.OrderBy(x => x).ToList()
                : Enumerable.Repeat(normalizedAnchor, laneCount).ToList();

            if (normalizedLaneStates.Count < laneCount)
            {
                normalizedLaneStates.AddRange(
                    Enumerable.Repeat(normalizedAnchor, laneCount - normalizedLaneStates.Count));
            }

            var state = new MachinePoolState
            {
                Machine = m,
                LaneAvailableAt = normalizedLaneStates
            };

            cache[machineCode] = state;
            return state;
        }

        private static void AssignReservationToLane(List<DateTime> lanes, DateTime start, DateTime end)
        {
            var bestIndex = 0;
            var bestAvailable = lanes[0];

            for (var i = 0; i < lanes.Count; i++)
            {
                if (lanes[i] <= start)
                {
                    bestIndex = i;
                    bestAvailable = lanes[i];
                    break;
                }

                if (lanes[i] < bestAvailable)
                {
                    bestIndex = i;
                    bestAvailable = lanes[i];
                }
            }

            var actualStart = bestAvailable > start ? bestAvailable : start;
            lanes[bestIndex] = end > actualStart ? end : actualStart;
        }

        private static (int laneIndex, DateTime freeAt) GetEarliestLane(List<DateTime> lanes)
        {
            var bestIndex = 0;
            var bestTime = lanes[0];

            for (var i = 1; i < lanes.Count; i++)
            {
                if (lanes[i] < bestTime)
                {
                    bestIndex = i;
                    bestTime = lanes[i];
                }
            }

            return (bestIndex, bestTime);
        }

        private static int SafeInt(int value, int fallback = 1)
            => value > 0 ? value : fallback;

        private static string GetStageUnit(string processCode)
        {
            return ProductionProcessSelectionHelper.Norm(processCode) switch
            {
                "DAN" => "sp",
                _ => "tờ"
            };
        }

        private static decimal GetStageRequiredUnits(
    string processCode,
    PlanningContext ctx,
    int stageIndex,
    IReadOnlyList<string?> routeCodes)
        {
            var pcode = ProductionProcessSelectionHelper.Norm(processCode);

            decimal fullQty;

            if (pcode == "RALO")
            {
                return Math.Max(1, ctx.NumberOfPlates);
            }

            if (pcode == "DAN")
            {
                fullQty = SafeInt(ctx.OrderQty, 1);
            }
            else if (pcode == "BOI" && ctx.WaveSheetsUsed > 0)
            {
                fullQty = ctx.WaveSheetsUsed;
            }
            else if (ctx.SheetsTotal > 0)
            {
                fullQty = ctx.SheetsTotal;
            }
            else if (ctx.SheetsRequired > 0)
            {
                fullQty = ctx.SheetsRequired;
            }
            else
            {
                fullQty = SafeInt(ctx.OrderQty, 1);
            }

            var isBoth = string.Equals(ctx.ProductionMethod, "BOTH", StringComparison.OrdinalIgnoreCase);

            if (!isBoth)
                return fullQty;

            var subCodes = ParseProcessCodesForScheduling(ctx.SubProductProcess);
            var subLastIndex = -1;

            for (var i = 0; i < routeCodes.Count; i++)
            {
                var code = ProductionProcessSelectionHelper.Norm(routeCodes[i]);
                if (subCodes.Contains(code))
                    subLastIndex = i;
            }

            if (subLastIndex < 0)
                return fullQty;

            var isCoveredBySub = stageIndex <= subLastIndex;

            if (!isCoveredBySub)
                return fullQty;

            var orderQty = SafeInt(ctx.OrderQty, 1);
            var nvlQty = ctx.NvlQty > 0
                ? ctx.NvlQty
                : Math.Max(orderQty - ctx.SubProductUsedQty, 0);

            if (nvlQty <= 0)
                return fullQty;

            var ratio = Math.Clamp((decimal)nvlQty / orderQty, 0m, 1m);

            return Math.Max(1m, Math.Ceiling(fullQty * ratio));
        }

        private static HashSet<string> ParseProcessCodesForScheduling(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return csv
                .Split(',', ';', '|', '/', '\\')
                .Select(ProductionProcessSelectionHelper.Norm)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static int GetSetupMinutes(string processCode, PlanningContext ctx)
        {
            var pcode = ProductionProcessSelectionHelper.Norm(processCode);

            return pcode switch
            {
                "RALO" => 10,
                "CAT" => 8,
                "IN" => 15 + (ctx.NumberOfPlates * 3),
                "PHU" => 10,
                "CAN" => 12,
                "BOI" => 10,
                "BE" => 12,
                "DUT" => 8,
                "DAN" => 10,
                _ => 10
            };
        }

        private static int GetHandoffMinutes(string? prevProcessCode, string currentProcessCode, PlanningContext ctx)
        {
            var pcode = ProductionProcessSelectionHelper.Norm(currentProcessCode);

            return pcode switch
            {
                "CAT" => 5,
                "IN" => 8,
                "PHU" => 8,
                "CAN" => 10,
                "BOI" => 8,
                "BE" => 10,
                "DUT" => 8,
                "DAN" => 5,
                _ => 5
            };
        }

        private static int GetMachineTurnaroundMinutes(string processCode)
        {
            var pcode = ProductionProcessSelectionHelper.Norm(processCode);

            return pcode switch
            {
                "IN" => 5,
                "PHU" => 4,
                "CAN" => 4,
                "BE" => 4,
                "DAN" => 3,
                _ => 3
            };
        }

        private static decimal GetComplexityFactor(string processCode, PlanningContext ctx)
        {
            var pcode = ProductionProcessSelectionHelper.Norm(processCode);
            decimal factor = 1.0m;

            if (pcode == "IN" && ctx.NumberOfPlates >= 4)
                factor += 0.12m;

            if ((pcode == "BE" || pcode == "DAN") &&
                (ctx.LengthMm ?? 0) * (ctx.WidthMm ?? 0) * (ctx.HeightMm ?? 0) > 2_000_000)
            {
                factor += 0.10m;
            }

            if (!ctx.IsOneSideBox && (pcode == "BOI" || pcode == "DAN"))
                factor += 0.05m;

            if (ctx.OrderQty >= 10000)
                factor += 0.03m;

            return factor;
        }

        private static decimal GetEffectiveCapacityPerHour(machine m)
        {
            var eff = m.efficiency_percent <= 0 ? 100m : m.efficiency_percent;
            var raw = (decimal)m.capacity_per_hour * (eff / 100m);
            return raw > 0m ? raw : 1m;
        }

        private static double EstimateStageDurationHours(
            string processCode,
            decimal requiredUnits,
            machine m,
            PlanningContext ctx)
        {
            var effectiveCap = GetEffectiveCapacityPerHour(m);
            var setupMinutes = GetSetupMinutes(processCode, ctx);
            var complexity = GetComplexityFactor(processCode, ctx);

            var runHours = requiredUnits <= 0
                ? 0.05m
                : (requiredUnits / effectiveCap) * complexity;

            var totalHours = (setupMinutes / 60m) + runHours;

            if (totalHours <= 0.05m)
                totalHours = 0.05m;

            return (double)Math.Round(totalHours, 4);
        }

        private DateTime EstimateInitialPlanningAnchor(
    PlanningContext ctx,
    DateTime scheduledAt,
    int stageCount,
    int minStartWaitMinutes)
        {
            var leadMinutes = Math.Max(_opt.MinimumPlanningLeadMinutes, _opt.InitialLeadMinutes);

            if (stageCount >= _opt.LongRouteStageThreshold)
                leadMinutes += _opt.LongRouteExtraLeadMinutes;

            if (ctx.OrderQty >= _opt.LargeOrderQtyThreshold)
                leadMinutes += _opt.LargeOrderExtraLeadMinutes;

            if (ctx.SheetsTotal >= _opt.LargeSheetsThreshold)
                leadMinutes += Math.Max(15, _opt.LargeOrderExtraLeadMinutes / 2);

            if (ctx.NumberOfPlates >= _opt.HighPlateThreshold)
                leadMinutes += _opt.HighPlateExtraLeadMinutes;

            var selected = ProductionProcessSelectionHelper.ParseCsv(ctx.RawProductionProcessCsv);

            if (selected.Contains("IN"))
                leadMinutes += 10;

            if (selected.Contains("CAN") || selected.Contains("BOI"))
                leadMinutes += 10;

            leadMinutes = Math.Max(leadMinutes, minStartWaitMinutes);

            return _cal.NormalizeStart(scheduledAt.AddMinutes(leadMinutes));
        }

        private async Task<PlanBuildResult> BuildStagePlansFromAnchorAsync(
            PlanningContext ctx,
            DateTime planningAnchor,
            List<product_type_process> steps,
            string normalizedCsv,
            CancellationToken ct)
        {
            var machineIntervalCache = new Dictionary<string, List<MachineBusyInterval>>(StringComparer.OrdinalIgnoreCase);
            var candidateCache = new Dictionary<string, List<machine>>(StringComparer.OrdinalIgnoreCase);

            var result = new List<StagePlanDraft>();
            DateTime? prevEnd = null;
            string? prevCode = null;
            DateTime? raloEnd = null;

            var routeCodes = steps
    .OrderBy(x => x.seq_num)
    .Select(x => (string?)x.process_code)
    .ToList();

            foreach (var step in steps.OrderBy(x => x.seq_num))
            {
                var pcode = ProductionProcessSelectionHelper.Norm(step.process_code);
                if (string.IsNullOrWhiteSpace(pcode))
                    throw new Exception($"process_code missing for process_id={step.process_id}");

                var unit = GetStageUnit(pcode);
                var stageIndex = result.Count;
                var requiredUnits = GetStageRequiredUnits(
                    pcode,
                    ctx,
                    stageIndex,
                    routeCodes);
                var candidates = await GetCandidateMachinesAsync(step, candidateCache, ct);
                if (candidates.Count == 0)
                    throw new Exception($"No active machine found for process_code={pcode}");

                StagePlanDraft? best = null;

                foreach (var candidate in candidates)
                {
                    var machineCode = candidate.machine_code?.Trim();

                    if (string.IsNullOrWhiteSpace(machineCode))
                        throw new InvalidOperationException($"Machine thiếu machine_code. machine_id={candidate.machine_id}");

                    if (!machineIntervalCache.TryGetValue(machineCode, out var intervals))
                    {
                        intervals = await LoadMachineBusyIntervalsAsync(
                            machineCode,
                            planningAnchor,
                            ct);

                        machineIntervalCache[machineCode] = intervals;
                    }

                    var independent = ProductionFlowHelper.IsInitialParallel(pcode);

                    var handoffMinutes = (!independent && prevEnd.HasValue)
                        ? GetHandoffMinutes(prevCode, pcode, ctx)
                        : 0;

                    var earliestByFlow = independent
                        ? planningAnchor
                        : (prevEnd.HasValue
                            ? prevEnd.Value.AddMinutes(handoffMinutes)
                            : planningAnchor);

                    if (!independent && raloEnd.HasValue && earliestByFlow < raloEnd.Value)
                        earliestByFlow = raloEnd.Value;

                    var setupMinutes = GetSetupMinutes(pcode, ctx);
                    var effectiveCap = GetEffectiveCapacityPerHour(candidate);
                    var durationHours = EstimateStageDurationHours(pcode, requiredUnits, candidate, ctx);

                    var plannedStart = FindEarliestMachineSlot(
                        candidate,
                        pcode,
                        earliestByFlow,
                        durationHours,
                        intervals);

                    var plannedEnd = _cal.AddWorkingHours(plannedStart, durationHours);

                    var draft = new StagePlanDraft
                    {
                        ProcessId = step.process_id,
                        SeqNum = step.seq_num,
                        ProcessName = step.process_name,
                        ProcessCode = pcode,
                        MachineCode = candidate.machine_code,
                        MachineEntity = candidate,
                        LaneIndex = 0,
                        Unit = unit,
                        RequiredUnits = requiredUnits,
                        EffectiveCapacityPerHour = effectiveCap,
                        SetupMinutes = setupMinutes,
                        HandoffMinutes = handoffMinutes,
                        PlannedStart = plannedStart,
                        PlannedEnd = plannedEnd
                    };

                    if (best == null ||
                        draft.PlannedEnd < best.PlannedEnd ||
                        (draft.PlannedEnd == best.PlannedEnd && draft.PlannedStart < best.PlannedStart))
                    {
                        best = draft;
                    }
                }

                if (best == null)
                    throw new Exception($"Cannot build plan for process_code={pcode}");

                var selectedMachineCode = best.MachineCode.Trim();

                if (!machineIntervalCache.TryGetValue(selectedMachineCode, out var selectedIntervals))
                {
                    selectedIntervals = await LoadMachineBusyIntervalsAsync(
                        selectedMachineCode,
                        planningAnchor,
                        ct);

                    machineIntervalCache[selectedMachineCode] = selectedIntervals;
                }

                selectedIntervals.Add(new MachineBusyInterval
                {
                    Start = best.PlannedStart,
                    End = best.PlannedEnd.AddMinutes(GetMachineTurnaroundMinutes(best.ProcessCode))
                });

                result.Add(best);

                if (ProductionFlowHelper.IsRalo(best.ProcessCode))
                    raloEnd = best.PlannedEnd;

                prevEnd = best.PlannedEnd;
                prevCode = best.ProcessCode;
            }

            return new PlanBuildResult
            {
                PlanningAnchor = planningAnchor,
                NormalizedProcessCsv = normalizedCsv,
                Stages = result
            };
        }

        private DateTime ResolveFinishDeadline(DateTime deliveryDate)
        {
            var due = DateTime.SpecifyKind(deliveryDate, DateTimeKind.Unspecified);

            // delivery_date thường là date-only -> map thành cuối ngày giao hàng
            if (due.TimeOfDay == TimeSpan.Zero)
            {
                var cutoffHour = _opt.DeliveryCutoffHour <= 0 ? 17 : _opt.DeliveryCutoffHour;
                due = due.Date.AddHours(cutoffHour);
            }

            if (_opt.DueDateSafetyHours > 0)
                due = due.AddHours(-_opt.DueDateSafetyHours);

            return due;
        }

        private async Task<PlanBuildResult?> FindLatestOnTimePlanAsync(
            PlanningContext ctx,
            List<product_type_process> steps,
            string normalizedCsv,
            DateTime earliestAnchor,
            DateTime finishDeadline,
            PlanBuildResult seedPlan,
            CancellationToken ct)
        {
            if (seedPlan.Stages.Count == 0)
                return seedPlan;

            var seedStart = seedPlan.Stages.Min(x => x.PlannedStart);
            var seedEnd = seedPlan.Stages.Max(x => x.PlannedEnd);
            var totalSpan = seedEnd - seedStart;

            var candidateAnchor = _cal.NormalizeStart(finishDeadline - totalSpan);
            if (candidateAnchor < earliestAnchor)
                candidateAnchor = earliestAnchor;

            var stepMinutes = Math.Max(5, _opt.AnchorSearchStepMinutes);

            /*
             * Thay vì quét tuyến tính từng bước 15 phút (có thể tới hàng trăm lần build plan),
             * ta ưu tiên anchor muộn nhất có thể (just-in-time) và lùi dần theo bước lớn hơn,
             * vừa lùi vừa kiểm tra. Nếu bước lớn vượt qua thì quay lại quét chi tiết trong
             * đúng 1 khoảng nhỏ => tổng số lần build plan giảm đáng kể.
             */

            // Lần 1: thử đúng anchor muộn nhất (kỳ vọng vừa khít deadline).
            var probe = await TryBuildPlanAtAnchorAsync(ctx, candidateAnchor, steps, normalizedCsv, finishDeadline, ct);
            if (probe != null)
                return probe;

            var coarseStep = Math.Max(stepMinutes, 60);

            var linear = candidateAnchor;
            var totalMinutesLinear = Math.Max(0, (linear - earliestAnchor).TotalMinutes);
            var maxLinearIterations = Math.Max(1, (int)Math.Ceiling(totalMinutesLinear / coarseStep) + 1);

            for (var i = 0; i < maxLinearIterations; i++)
            {
                linear = linear.AddMinutes(-coarseStep);
                if (linear < earliestAnchor)
                    break;

                var plan = await TryBuildPlanAtAnchorAsync(ctx, linear, steps, normalizedCsv, finishDeadline, ct);
                if (plan != null)
                    return plan;
            }

            return null;
        }

        /// <summary>
        /// Build thử plan tại 1 anchor; trả về plan nếu kịp deadline, ngược lại null.
        /// </summary>
        private async Task<PlanBuildResult?> TryBuildPlanAtAnchorAsync(
            PlanningContext ctx,
            DateTime anchor,
            List<product_type_process> steps,
            string normalizedCsv,
            DateTime finishDeadline,
            CancellationToken ct)
        {
            var plan = await BuildStagePlansFromAnchorAsync(
                ctx,
                anchor,
                steps,
                normalizedCsv,
                ct);

            var finish = plan.Stages.Count == 0
                ? anchor
                : plan.Stages.Max(x => x.PlannedEnd);

            return finish <= finishDeadline ? plan : null;
        }

        private static bool IsFinished(task t)
        {
            return string.Equals(t.status, "Finished", StringComparison.OrdinalIgnoreCase)
                   || t.end_time != null;
        }
        private sealed class MachinePoolState
        {
            public machine Machine { get; init; } = null!;
            public List<DateTime> LaneAvailableAt { get; init; } = new();
        }
        private async Task<DateTime> ResolveQueueAnchorAsync(
    PlanningContext ctx,
    DateTime proposedAnchor,
    CancellationToken ct)
        {
            if (!_opt.enforce_fifo_by_order_date)
                return proposedAnchor;

            if (!ctx.OrderId.HasValue || ctx.OrderId.Value <= 0)
                return proposedAnchor;

            var currentOrderId = ctx.OrderId.Value;
            var currentOrderDate = DateTime.SpecifyKind(ctx.QueueDateTime, DateTimeKind.Unspecified);

            var olderQueueTails = await _productionExecutionRepo.GetOlderQueueTailsAsync(currentOrderId, currentOrderDate, ct);

            var maxOlderTail = olderQueueTails
                .Where(x => x.queue_tail.HasValue)
                .Select(x => x.queue_tail!.Value)
                .DefaultIfEmpty(DateTime.MinValue)
                .Max();

            if (maxOlderTail == DateTime.MinValue)
                return proposedAnchor;

            var gapMinutes = Math.Max(0, _opt.order_gap_minutes);
            var fifoAnchor = _cal.NormalizeStart(maxOlderTail.AddMinutes(gapMinutes));

            return fifoAnchor > proposedAnchor ? fifoAnchor : proposedAnchor;
        }

        private sealed class SubProductCompletedContext
        {
            public bool is_sub_product_mode { get; init; }
            public int? sub_product_id { get; init; }
            public string? raw_product_process { get; init; }
            public HashSet<string> finished_process_codes { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        }

        private static string NormProcessCode(string? code)
        {
            return (code ?? "")
                .Trim()
                .ToUpperInvariant()
                .Replace(" ", "_")
                .Replace("-", "_");
        }

        private static HashSet<string> ParseProcessCodes(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return csv
                .Split(
                    new[] { ',', ';', '|', '/', '\\' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(NormProcessCode)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private async Task<SubProductCompletedContext> ResolveSubProductCompletedContextAsync(
            production prod,
            IReadOnlyList<StagePlanDraft> stages,
            PlanningContext ctx,
            DateTime now,
            CancellationToken ct)
        {
            var empty = new SubProductCompletedContext();

            if (prod.is_full_process != false)
                return empty;

            if (!prod.sub_product_id.HasValue || prod.sub_product_id.Value <= 0)
                return empty;

            var sub = await _productionExecutionRepo.GetSubProductByIdAsync(prod.sub_product_id.Value, ct);

            if (sub == null || string.IsNullOrWhiteSpace(sub.product_process))
                return empty;

            var selectedCodes = ParseProcessCodes(sub.product_process);

            if (selectedCodes.Count == 0)
                return empty;

            var orderedStages = stages
                .OrderBy(x => x.SeqNum)
                .ToList();

            var maxCompletedSeq = orderedStages
                .Where(x => selectedCodes.Contains(NormProcessCode(x.ProcessCode)))
                .Select(x => (int?)x.SeqNum)
                .Max();

            if (!maxCompletedSeq.HasValue)
                return empty;

            var finishedCodes = orderedStages
                .Where(x => x.SeqNum <= maxCompletedSeq.Value)
                .Select(x => NormProcessCode(x.ProcessCode))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return new SubProductCompletedContext
            {
                is_sub_product_mode = true,
                sub_product_id = sub.id,
                raw_product_process = sub.product_process,
                finished_process_codes = finishedCodes
            };
        }

        private static int ResolveQtyGoodForAutoFinishedTask(
            string? processCode,
            int stageIndex,
            IReadOnlyList<string?> routeProcessCodes,
            PlanningContext ctx)
        {
            var pcode = NormProcessCode(processCode);

            var sheetsTotal = Math.Max(ctx.SheetsTotal, ctx.SheetsRequired);
            if (sheetsTotal <= 0)
                sheetsTotal = Math.Max(1, ctx.OrderQty);

            var nUp = ctx.NUp <= 0 ? 1 : ctx.NUp;
            var numberOfPlates = ctx.NumberOfPlates <= 0 ? 1 : ctx.NumberOfPlates;

            return StageQuantityHelper.GetProductionOutputCap(
                currentCode: pcode,
                currentStageIndex: stageIndex,
                routeProcessCodes: routeProcessCodes,
                sheetsTotal: sheetsTotal,
                nUp: nUp,
                numberOfPlates: numberOfPlates);
        }

        private async Task CreateSubProductFinishedLogsAsync(
            List<task> tasks,
            IReadOnlyList<StagePlanDraft> stages,
            SubProductCompletedContext subProductContext,
            PlanningContext ctx,
            DateTime now,
            CancellationToken ct)
        {
            if (!subProductContext.is_sub_product_mode)
                return;

            var orderedStages = stages
                .OrderBy(x => x.SeqNum)
                .ToList();

            var routeCodes = orderedStages
                .Select(x => (string?)x.ProcessCode)
                .ToList();

            var taskByProcessId = tasks
                .Where(x => x.process_id.HasValue)
                .ToDictionary(x => x.process_id!.Value, x => x);

            for (var i = 0; i < orderedStages.Count; i++)
            {
                var stage = orderedStages[i];
                var pcode = NormProcessCode(stage.ProcessCode);

                if (!subProductContext.finished_process_codes.Contains(pcode))
                    continue;

                if (!taskByProcessId.TryGetValue(stage.ProcessId, out var t))
                    continue;

                var alreadyHasLog = await _productionExecutionRepo.TaskLogExistsAsync(t.task_id, "Finished", ct);

                if (alreadyHasLog)
                    continue;

                var qtyGood = ResolveQtyGoodForAutoFinishedTask(
                    stage.ProcessCode,
                    i,
                    routeCodes,
                    ctx);

                await _productionExecutionRepo.AddTaskLogAsync(new task_log
                {
                    task_id = t.task_id,
                    scanned_code = $"SUB_PRODUCT-{subProductContext.sub_product_id}",
                    action_type = "Finished",
                    qty_good = qtyGood,
                    log_time = now,
                    scanned_by_user_id = null,
                    reason = null,
                    report_image_url = null,
                    material_usage_json = null
                });
            }

            await _productionExecutionRepo.SaveChangesAsync(ct);
        }

        private async Task<List<MachineBusyInterval>> LoadMachineBusyIntervalsAsync(
    string machineCode,
    DateTime anchor,
    CancellationToken ct)
        {
            var key = (machineCode ?? "").Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(key))
                return new List<MachineBusyInterval>();

            var rows = await _productionExecutionRepo.GetBusyIntervalsByMachineAsync(key, ct);

            return rows
                .Where(x => x.Start.HasValue && x.End.HasValue)
                .Select(x => new MachineBusyInterval
                {
                    Start = DateTime.SpecifyKind(x.Start!.Value, DateTimeKind.Unspecified),
                    End = DateTime.SpecifyKind(x.End!.Value, DateTimeKind.Unspecified)
                })
                .Where(x => x.End > anchor)
                .OrderBy(x => x.Start)
                .ToList();
        }

        private DateTime FindEarliestMachineSlot(
    machine machine,
    string processCode,
    DateTime earliestStart,
    double durationHours,
    List<MachineBusyInterval> intervals)
        {
            var capacity = Math.Max(1, machine.quantity);
            var cursor = _cal.NormalizeStart(earliestStart);

            for (var guard = 0; guard < 5000; guard++)
            {
                var plannedEnd = _cal.AddWorkingHours(cursor, durationHours);

                var overlapping = intervals
                    .Where(x => x.Start < plannedEnd && x.End > cursor)
                    .OrderBy(x => x.End)
                    .ToList();

                if (overlapping.Count < capacity)
                    return cursor;

                /*
                 * Nhảy tới lúc một reservation kết thúc để thử lại.
                 */
                var nextCursor = overlapping.Min(x => x.End)
                    .AddMinutes(GetMachineTurnaroundMinutes(processCode));

                cursor = _cal.NormalizeStart(nextCursor);
            }

            throw new InvalidOperationException(
                $"Không tìm được slot trống cho máy {machine.machine_code}, process={processCode}.");
        }

        private static List<string> ParseProcessRouteForScheduling(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
                return new List<string>();

            return csv
                .Split(new[] { ',', ';', '|', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormScheduleCode)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(FullRouteIndexForScheduling)
                .ToList();
        }

        private static string NormScheduleCode(string? value)
        {
            return (value ?? "")
                .Trim()
                .ToUpperInvariant()
                .Replace(" ", "_")
                .Replace("-", "_");
        }

        private static int FullRouteIndexForScheduling(string? code)
        {
            return NormScheduleCode(code) switch
            {
                "RALO" => 1,
                "CAT" => 2,
                "IN" => 3,
                "PHU" => 4,
                "CAN" => 5,
                "CAN_MANG" => 5,
                "BOI" => 6,
                "BE" => 7,
                "DUT" => 8,
                "DAN" => 9,
                _ => 999
            };
        }

        private static Dictionary<string, decimal> BuildRequiredUnitsForSingleSchedule(
            PlanningContext ctx,
            List<string> processCodes)
        {
            var result = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

            var orderQty = ctx.OrderQty > 0 ? ctx.OrderQty : 1;
            var sheetsRequired = ctx.SheetsRequired > 0 ? ctx.SheetsRequired : orderQty;
            var sheetsTotal = ctx.SheetsTotal > 0 ? ctx.SheetsTotal : sheetsRequired;

            foreach (var codeRaw in processCodes)
            {
                var code = NormScheduleCode(codeRaw);

                decimal units = code switch
                {
                    /*
                     * RALO chạy theo số bản kẽm.
                     * Nếu ctx không có NumberOfPlates thì fallback 1.
                     */
                    "RALO" => ctx.NumberOfPlates > 0 ? ctx.NumberOfPlates : 1,

                    /*
                     * CAT/IN/PHU/CAN/BOI/BE/DUT thường chạy theo số tờ/sheet.
                     */
                    "CAT" => sheetsTotal,
                    "IN" => sheetsTotal,
                    "PHU" => sheetsTotal,
                    "CAN" => sheetsTotal,
                    "BOI" => sheetsTotal,
                    "BE" => sheetsTotal,
                    "DUT" => sheetsTotal,

                    /*
                     * DAN có thể theo thành phẩm/sp.
                     */
                    "DAN" => orderQty,

                    _ => orderQty
                };

                result[code] = Math.Max(1, units);
            }

            return result;
        }

        private sealed class StagePlanDraft
        {
            public int ProcessId { get; init; }
            public int SeqNum { get; init; }
            public string ProcessName { get; init; } = "";
            public string ProcessCode { get; init; } = "";
            public string MachineCode { get; init; } = "";
            public machine MachineEntity { get; init; } = null!;
            public int LaneIndex { get; init; }
            public string Unit { get; init; } = "";
            public decimal RequiredUnits { get; init; }
            public decimal EffectiveCapacityPerHour { get; init; }
            public int SetupMinutes { get; init; }
            public int HandoffMinutes { get; init; }
            public DateTime PlannedStart { get; init; }
            public DateTime PlannedEnd { get; init; }
        }

        private sealed class MachineBusyInterval
        {
            public DateTime Start { get; set; }

            public DateTime End { get; set; }
        }

        private sealed class PlanBuildResult
        {
            public DateTime PlanningAnchor { get; init; }
            public string NormalizedProcessCsv { get; init; } = "";
            public List<StagePlanDraft> Stages { get; init; } = new();
        }
    }
}
