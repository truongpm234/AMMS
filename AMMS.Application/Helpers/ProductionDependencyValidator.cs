using AMMS.Infrastructure.DBContext;
using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Interfaces;
using AMMS.Infrastructure.Models;

namespace AMMS.Application.Helpers;

public sealed class ProductionDependencyCheckResult
{
    public bool can_start { get; set; } = true;

    public List<ProductionDependencyIssueDto> issues { get; set; } = new();

    public string message =>
        can_start
            ? "OK"
            : string.Join(" | ", issues.Select(x => x.message));
}

public sealed class ProductionDependencyIssueDto
{
    public int order_id { get; set; }

    public int current_task_id { get; set; }

    public string? current_process_code { get; set; }

    public string? previous_process_code { get; set; }

    public int? previous_task_id { get; set; }

    public string? previous_task_status { get; set; }

    public string message { get; set; } = "";
}

public static class ProductionDependencyValidator
{
    private static readonly HashSet<string> SubHeadCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "RALO",
        "CAT",
        "IN"
    };

    public static async Task<ProductionDependencyCheckResult> CheckProductionCanStartAsync(
        IProductionExecutionRepository repo,
        int prodId,
        CancellationToken ct = default)
    {
        var firstTask = await repo.GetFirstTaskWithProcessByProdIdAsync(prodId, ct);

        if (firstTask == null)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        message = $"LSX {prodId} chua có task."
                    }
                }
            };
        }

        return await CheckTaskCanStartAsync(repo, firstTask.task_id, ct);
    }

    public static async Task<ProductionDependencyCheckResult> CheckTaskCanStartAsync(
        IProductionExecutionRepository repo,
        int taskId,
        CancellationToken ct = default)
    {
        var currentTask = await repo.GetTaskWithProcessAndProdAsync(taskId, ct);

        if (currentTask == null)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        current_task_id = taskId,
                        message = $"Task {taskId} không t?n t?i."
                    }
                }
            };
        }

        if (!currentTask.prod_id.HasValue)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        current_task_id = taskId,
                        message = $"Task {taskId} chua g?n production."
                    }
                }
            };
        }

        var currentProd = await repo.GetProductionWithTrackingByIdAsync(currentTask.prod_id.Value, ct);

        if (currentProd == null)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        current_task_id = taskId,
                        message = $"Không tìm th?y production c?a task {taskId}."
                    }
                }
            };
        }

        var currentProcessCode = Norm(currentTask.process?.process_code);

        if (string.IsNullOrWhiteSpace(currentProcessCode))
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        current_task_id = taskId,
                        message = $"Task {taskId} chua có process_code."
                    }
                }
            };
        }

        /*
         * 1. Check riêng cho case SUB/BOTH:
         * Production sau ch? du?c start khi production d?u RALO,CAT,IN dã Importing.
         *
         * FIX quan tr?ng:
         * Không du?c nh?n di?n production d?u SUB b?ng prod_method = SUB/BOTH.
         * Vì production SPLIT BE,DUT,DAN cung k? th?a prod_method = SUB/BOTH.
         * Ch? nh?n di?n b?ng actual path task c?a production dó.
         */
        var subHeadGate = await CheckSubHeadProductionMustBeImportingAsync(
            repo,
            currentProd,
            currentTask.task_id,
            ct);

        if (!subHeadGate.can_start)
            return subHeadGate;

        /*
         * 2. Check pipeline n?i b? trong cùng production.
         * Ví d?:
         * - GROUP PHU,CAN: CAN ch? du?c start khi PHU Finished.
         * - SPLIT BE,DUT,DAN: DUT ch? du?c start khi BE Finished.
         * - SINGLE RALO,CAT,IN: CAT ch? du?c start khi RALO Finished.
         */
        var internalPipeline = await CheckInternalProductionPipelineAsync(
            repo,
            currentTask,
            ct);

        if (!internalPipeline.ok)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = false,
                issues = new List<ProductionDependencyIssueDto>
                {
                    new()
                    {
                        current_task_id = taskId,
                        current_process_code = currentProcessCode,
                        message = internalPipeline.message
                    }
                }
            };
        }

        /*
         * 3. Check pipeline logic theo order path.
         * Ðây là ph?n n?i gi?a các production:
         * - GROUP PHU ph?i d?i SINGLE IN c?a t?ng order.
         * - SPLIT BE ph?i d?i GROUP CAN.
         *
         * Nhung không du?c check b?a theo order_id r?i l?y nh?m production sau.
         * Ph?i tìm dúng previous process code theo order path.
         */
        var orderIds = await ResolveOrderIdsOfProductionAsync(
            repo,
            currentProd.prod_id,
            ct);

        if (orderIds.Count == 0)
            return new ProductionDependencyCheckResult { can_start = true };
        var result = new ProductionDependencyCheckResult
        {
            can_start = true
        };

        foreach (var orderId in orderIds)
        {
            var route = await GetOrderRouteAsync(repo, orderId, ct);

            if (route.Count == 0)
                continue;

            var previousCode = ResolvePreviousCode(route, currentProcessCode);

            if (string.IsNullOrWhiteSpace(previousCode))
                continue;

            /*
 * FIX CHÍNH:
 * V?i pure SUB, công do?n tru?c dó có th? n?m trong sub_product,
 * không n?m trong tasks c?a order hi?n t?i.
 *
 * Ví d?:
 * - order route: RALO,CAT,IN,PHU,CAN,BE,DUT,DAN
 * - sub_product.product_process = RALO,CAT,IN
 * - currentProcessCode = PHU
 * - previousCode = IN
 *
 * Khi dó không du?c di tìm task IN trong production hi?n t?i,
 * vì IN dã n?m trong bán thành ph?m kho.
 */
            var previousSatisfiedBySubProduct =
                await IsPreviousStageSatisfiedByExternalSubProductAsync(
                    repo,
                    currentProd,
                    currentProcessCode,
                    previousCode,
                    route,
                    ct);

            if (previousSatisfiedBySubProduct)
                continue;

            var previous = await FindPreviousStageForOrderAsync(
                repo,
                orderId,
                previousCode,
                ct);

            var previousFinished =
                previous != null &&
                IsFinished(previous.status, previous.end_time);

            if (!previousFinished)
            {
                result.can_start = false;

                result.issues.Add(new ProductionDependencyIssueDto
                {
                    order_id = orderId,
                    current_task_id = taskId,
                    current_process_code = currentProcessCode,
                    previous_process_code = previousCode,
                    previous_task_id = previous?.task_id,
                    previous_task_status = previous?.status,
                    message =
                        $"Order {orderId}: công do?n {taskId} chua du?c b?t d?u vì công do?n tru?c dó {previous?.task_id} chua Finished."
                });
            }
        }

        return result;
    }

    private static async Task<bool> IsPureExternalSubProductionAsync(
    IProductionExecutionRepository repo,
    production prod,
    CancellationToken ct)
    {
        var method = Norm(prod.prod_method);

        if (method != "SUB")
            return false;

        if (!prod.sub_product_id.HasValue || prod.sub_product_id.Value <= 0)
            return false;

        if (prod.sub_product_used_qty <= 0)
            return false;

        /*
         * Pure SUB: dùng hoàn toàn bán thành ph?m.
         * N?u nvl_qty > 0 thì không coi là pure SUB.
         */
        if (prod.nvl_qty > 0)
            return false;

        /*
         * Ch? c?n sub_product t?n t?i.
         * Không check quantity t?i dây vì lúc duy?t method có th? dã xu?t/gi? BTP,
         * quantity trong kho có th? dã gi?m sau khi t?o phi?u xu?t.
         */
        var subExists = await repo.SubProductExistsAsync(prod.sub_product_id.Value, ct);

        return subExists;
    }
    private static async Task<bool> IsPreviousStageSatisfiedByExternalSubProductAsync(
        IProductionExecutionRepository repo,
        production currentProd,
        string currentProcessCode,
        string previousProcessCode,
        IReadOnlyList<string> orderRouteCodes,
        CancellationToken ct)
    {
        if (!await IsPureExternalSubProductionAsync(repo, currentProd, ct))
            return false;

        if (!currentProd.sub_product_id.HasValue || currentProd.sub_product_id.Value <= 0)
            return false;

        var subCodes = await GetSubProductProcessCodesAsync(
            repo,
            currentProd.sub_product_id.Value,
            ct);

        /*
         * N?u không d?c du?c product_process c?a sub_product,
         * fallback an toàn:
         * - ch? b? qua previous khi current task là task d?u tiên c?a production SUB.
         */
        if (subCodes.Count == 0)
        {
            return await IsFirstTaskOfProductionAsync(
                repo,
                currentProd.prod_id,
                currentProcessCode,
                ct);
        }

        var prev = Norm(previousProcessCode);
        var curr = Norm(currentProcessCode);

        /*
         * previousCode ph?i th?t s? n?m trong sub_product.
         * Ví d? sub_product = RALO,CAT,IN thì previous IN du?c xem là dã có.
         */
        if (!subCodes.Contains(prev, StringComparer.OrdinalIgnoreCase))
            return false;

        /*
         * currentCode không nên n?m trong sub_product n?a.
         * N?u current cung n?m trong sub_product thì nghia là dang start nh?m công do?n
         * mà l? ra dã có s?n trong BTP.
         */
        if (subCodes.Contains(curr, StringComparer.OrdinalIgnoreCase))
            return false;

        /*
         * Ki?m tra current ph?i n?m sau boundary cu?i cùng c?a sub_product trên route order.
         *
         * Ví d?:
         * route = RALO,CAT,IN,PHU,CAN,BE,DUT,DAN
         * sub  = RALO,CAT,IN
         * current PHU n?m sau IN => OK.
         */
        if (orderRouteCodes != null && orderRouteCodes.Count > 0)
        {
            var route = orderRouteCodes
                .Select(Norm)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            var currentIndex = route.FindIndex(x =>
                string.Equals(x, curr, StringComparison.OrdinalIgnoreCase));

            var subIndexes = subCodes
                .Select(code => route.FindIndex(x =>
                    string.Equals(x, code, StringComparison.OrdinalIgnoreCase)))
                .Where(index => index >= 0)
                .ToList();

            if (currentIndex >= 0 && subIndexes.Count > 0)
            {
                var subLastIndex = subIndexes.Max();
                return currentIndex > subLastIndex;
            }
        }

        /*
         * Fallback:
         * previous n?m trong sub_product và current không n?m trong sub_product
         * thì xem previous dã du?c th?a b?i BTP.
         */
        return true;
    }
    private static async Task<List<string>> GetSubProductProcessCodesAsync(
        IProductionExecutionRepository repo,
        int subProductId,
        CancellationToken ct)
    {
        var processCsv = await repo.GetSubProductProductProcessAsync(subProductId, ct);

        return ParseProcessCodes(processCsv);
    }
    private static List<string> ParseProcessCodes(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return new List<string>();

        return csv
            .Split(new[] { ',', ';', '|', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(Norm)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static async Task<bool> IsSubHeadProductionAsync(
        IProductionExecutionRepository repo,
        int prodId,
        CancellationToken ct)
    {
        var codes = (await GetProductionProcessCodesAsync(repo, prodId, ct))
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        return IsSubHeadProductionByCodes(codes);
    }

    private static async Task<bool> IsFirstTaskOfProductionAsync(
        IProductionExecutionRepository repo,
        int prodId,
        string currentProcessCode,
        CancellationToken ct)
    {
        var firstCode = await repo.GetFirstTaskProcessCodeAsync(prodId, ct);

        return string.Equals(
            Norm(firstCode),
            Norm(currentProcessCode),
            StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<ProductionDependencyCheckResult> CheckSubHeadProductionMustBeImportingAsync(
        IProductionExecutionRepository repo,
        production currentProd,
        int currentTaskId,
        CancellationToken ct)
    {
        var currentCodes = await GetProductionProcessCodesAsync(
            repo,
            currentProd.prod_id,
            ct);

        /*
         * N?u chính production hi?n t?i là production d?u RALO,CAT,IN
         * thì không t? ch?n chính nó.
         */
        if (await IsSubHeadProductionAsync(repo, currentProd.prod_id, ct))
        {
            return new ProductionDependencyCheckResult
            {
                can_start = true
            };
        }

        var currentMethod = Norm(currentProd.prod_method);

        /*
         * NVL full process thì không c?n b?t bu?c production d?u SUB Importing.
         */
        if (currentMethod != "SUB" && currentMethod != "BOTH")
        {
            return new ProductionDependencyCheckResult
            {
                can_start = true
            };
        }

        /*
         * FIX CHÍNH:
         * Pure SUB nghia là order dùng bán thành ph?m dã có trong kho.
         *
         * Tru?ng h?p này KHÔNG có production d?u RALO,CAT,IN trong cùng order.
         * Input c?a công do?n d?u hi?n t?i, ví d? PHU, l?y t? sub_product_id.
         *
         * Vì v?y không du?c b?t l?i:
         * "không tìm th?y production d?u RALO,CAT,IN d? xác nh?n d?u vào SUB"
         */
        if (await IsPureExternalSubProductionAsync(repo, currentProd, ct))
        {
            return new ProductionDependencyCheckResult
            {
                can_start = true
            };
        }

        /*
         * BOTH ho?c SUB không d? thông tin sub_product thì v?n gi? logic cu:
         * ph?i tìm production d?u RALO,CAT,IN d? d?m b?o d?u vào cho công do?n sau.
         */
        var orderIds = await ResolveOrderIdsOfProductionAsync(
            repo,
            currentProd.prod_id,
            ct);

        if (orderIds.Count == 0)
        {
            return new ProductionDependencyCheckResult
            {
                can_start = true
            };
        }

        var result = new ProductionDependencyCheckResult
        {
            can_start = true
        };

        foreach (var orderId in orderIds)
        {
            var headProductions = await FindSubHeadProductionsByOrderAsync(
            repo,
                orderId,
                excludeProdId: currentProd.prod_id,
                ct);

            if (headProductions.Count == 0)
            {
                result.can_start = false;
                result.issues.Add(new ProductionDependencyIssueDto
                {
                    order_id = orderId,
                    current_task_id = currentTaskId,
                    message =
                        $"Order {orderId}: không tìm th?y production d?u RALO,CAT,IN d? xác nh?n d?u vào SUB."
                });

                continue;
            }

            foreach (var head in headProductions)
            {
                var allTasksFinished = await AreAllProductionTasksFinishedAsync(
            repo,
                    head.prod_id,
                    ct);

                if (!allTasksFinished)
                {
                    result.can_start = false;
                    result.issues.Add(new ProductionDependencyIssueDto
                    {
                        order_id = orderId,
                        current_task_id = currentTaskId,
                        message =
                            $"Order {orderId}: production d?u RALO,CAT,IN chua hoàn thành task. " +
                            $"prod_id={head.prod_id}, status={head.status}."
                    });

                    continue;
                }

                if (!string.Equals(head.status, "Importing", StringComparison.OrdinalIgnoreCase))
                {
                    result.can_start = false;
                    result.issues.Add(new ProductionDependencyIssueDto
                    {
                        order_id = orderId,
                        current_task_id = currentTaskId,
                        message =
                            $"Order {orderId}: production d?u RALO,CAT,IN dã Finished task nhung chua chuy?n Importing. " +
                            $"Vui lòng g?i API PUT /api/Productions/mark-importing/{head.prod_id} tru?c khi start production sau. " +
                            $"Current prod_id={head.prod_id}, status={head.status}."
                    });
                }
            }
        }

        return result;
    }

    private sealed class SubHeadProductionRef
    {
        public int prod_id { get; init; }

        public string? code { get; init; }

        public string? status { get; init; }
    }

    private static async Task<List<SubHeadProductionRef>> FindSubHeadProductionsByOrderAsync(
        IProductionExecutionRepository repo,
        int orderId,
        int excludeProdId,
        CancellationToken ct)
    {
        var candidates = await repo.GetProductionsByOrderIdExcludingAsync(orderId, excludeProdId, ct);
















        var result = new List<SubHeadProductionRef>();

        foreach (var p in candidates)
        {
            var codes = await GetProductionProcessCodesAsync(
            repo,
                p.prod_id,
                ct);

            /*
             * Chỉ nhận production có actual task path thuộc RALO,CAT,IN.
             * Như vậy SPLIT BE,DUT,DAN sẽ không bị nhận nhầm dù prod_method = SUB.
             */
            if (!IsSubHeadProductionByCodes(codes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()))
                continue;

            result.Add(new SubHeadProductionRef
            {
                prod_id = p.prod_id,
                code = p.code,
                status = p.status
            });
        }

        return result;
    }

    private static async Task<(bool ok, string message)> CheckInternalProductionPipelineAsync(
        IProductionExecutionRepository repo,
        task currentTask,
        CancellationToken ct)
    {
        if (!currentTask.prod_id.HasValue)
            return (false, "Task thi?u prod_id.");

        if (!currentTask.seq_num.HasValue)
            return (false, "Task thi?u seq_num.");




        var previousUnfinishedTasks = await repo.GetUnfinishedPreviousTasksAsync(currentTask, ct);















        if (previousUnfinishedTasks.Count == 0)
            return (true, "");

        var first = previousUnfinishedTasks.First();

        return (false,
            $"Công do?n tru?c trong cùng production chua Finished: " +
            $"{first.process?.process_code ?? first.name}, " +
            $"task_id={first.task_id}, status={first.status}");
    }


















    private static async Task<PreviousStageTaskRef?> FindPreviousStageForOrderAsync(
        IProductionExecutionRepository repo,
        int orderId,
        string previousProcessCode,
        CancellationToken ct)
    {

        var candidates = await repo.GetPreviousStageCandidateTasksAsync(orderId, ct);

        return PickBestPreviousStage(
            candidates,
            previousProcessCode);
    }

    private static PreviousStageTaskRef? PickBestPreviousStage(
        List<PreviousStageTaskRef> rows,
        string processCode)
    {
        var code = Norm(processCode);

        return rows
            .Where(x => string.Equals(
                Norm(x.process_code),
                code,
                StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => IsFinished(x.status, x.end_time))
            .ThenByDescending(x => x.end_time ?? x.created_at ?? DateTime.MinValue)
            .ThenByDescending(x => x.task_id ?? 0)
            .FirstOrDefault();
    }

    private static async Task<List<int>> ResolveOrderIdsOfProductionAsync(
        IProductionExecutionRepository repo,
        int prodId,
        CancellationToken ct)
    {
        var prod = await repo.GetProductionSummaryByIdAsync(prodId, ct);










        if (prod == null)
            return new List<int>();

        if (prod.order_id.HasValue && prod.order_id.Value > 0)
            return new List<int> { prod.order_id.Value };

        /*
         * GROUP không có order_id.
         * L?y member order t? prod_orders.
         */
        return await repo.GetProdOrderOrderIdsAsync(prodId, ct);
    }









    private static async Task<List<string>> GetOrderRouteAsync(
        IProductionExecutionRepository repo,
        int orderId,
        CancellationToken ct)
    {
        return ParseCodes(await repo.GetFirstOrderItemProcessAsync(orderId, ct));
    }








    private static async Task<string> GetProductionProcessCodesAsync(
        IProductionExecutionRepository repo,
        int prodId,
        CancellationToken ct)
    {
        var rows = await repo.GetProductionProcessCodesAsync(prodId, ct);

        return string.Join(",", rows
            .Select(Norm)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static bool IsSubHeadProductionByCodes(List<string> codes)
    {
        if (codes == null || codes.Count == 0)
            return false;

        /*
         * Production d?u SUB có path ch? n?m trong RALO,CAT,IN.
         * Ví d? h?p l?:
         * - RALO,CAT,IN
         * - RALO,IN
         * - IN
         *
         * Không h?p l?:
         * - BE,DUT,DAN
         * - PHU,CAN
         */
        return codes.All(x => SubHeadCodes.Contains(Norm(x)));
    }

    private static async Task<bool> AreAllProductionTasksFinishedAsync(
        IProductionExecutionRepository repo,
        int prodId,
        CancellationToken ct)
    {
        var tasks = await repo.GetProductionTaskSummaryAsync(prodId, ct);









        if (tasks.Count == 0)
            return false;

        return tasks.All(x =>
            string.Equals(x.status, "Finished", StringComparison.OrdinalIgnoreCase) ||
            x.end_time != null);
    }

    private static string? ResolvePreviousCode(
        List<string> route,
        string currentCode)
    {
        if (route == null || route.Count == 0)
            return null;

        var current = Norm(currentCode);

        var index = route.FindIndex(x =>
            string.Equals(
                Norm(x),
                current,
                StringComparison.OrdinalIgnoreCase));

        if (index <= 0)
            return null;

        return route[index - 1];
    }

    private static List<string> ParseCodes(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new List<string>();

        return raw
            .Split(new[] { ',', ';', '|', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(Norm)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Norm(string? code)
    {
        return (code ?? "")
            .Trim()
            .ToUpperInvariant()
            .Replace(" ", "_")
            .Replace("-", "_");
    }

    private static bool IsFinished(string? status, DateTime? endTime)
    {
        return string.Equals(status, "Finished", StringComparison.OrdinalIgnoreCase)
               || endTime != null;
    }
}
