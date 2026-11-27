using AMMS.Infrastructure.Entities;
using AMMS.Infrastructure.Models;

namespace AMMS.Infrastructure.Interfaces
{
    /// <summary>
    /// Repository cho luồng thực thi sản xuất (production execution) và quét QR tại xưởng.
    /// Toàn bộ truy vấn LINQ / EF Core của ProductionService, GroupProductionService,
    /// TaskScanService và các helper đi kèm được gom về đây.
    /// </summary>
    public partial interface IProductionExecutionRepository
    {
        // ===================== transaction helpers =====================
        Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
        Task<int> SaveChangesAsync(CancellationToken ct = default);

        Task AddProductionAsync(production entity);
        void UpdateProduction(production entity);
        void RemoveTasks(IEnumerable<task> tasks);
        Task AddTasksAsync(IEnumerable<task> tasks);
        Task AddTaskLogAsync(task_log log);
        Task AddProdOrderAsync(prod_order entity);
        Task AddTaskQtyAsync(task_qty entity);

        // ===================== production =====================
        Task<production?> GetProductionWithTrackingByIdAsync(int prodId, CancellationToken ct = default);
        Task<production?> GetProductionTrackedByIdAsync(int prodId, CancellationToken ct = default);
        Task<production?> GetProductionByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<production?> GetLatestProductionByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<production>> GetGroupProductionsAsync(CancellationToken ct = default);
        Task<List<production>> GetProductionsInProgressAsync(CancellationToken ct = default);
        Task<List<production>> GetProductionsByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<List<production>> GetProductionsByTaskIdAsync(int taskId, CancellationToken ct = default);
        Task<List<production>> GetProductionsByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<DateTime?> GetNearestActiveDeliveryDateAsync(CancellationToken ct = default);

        // ===================== prod_order =====================
        Task<List<prod_order>> GetProdOrdersByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<int> CountActiveProdOrdersAsync(int prodId, CancellationToken ct = default);
        Task<prod_order?> GetProdOrderAsync(int prodId, int orderId, CancellationToken ct = default);

        // ===================== order / request / quote =====================
        Task<order?> GetOrderForUpdateAsync(int orderId, CancellationToken ct = default);
        Task<order?> GetOrderWithTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<order>> GetOrdersByIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<List<order>> GetOrdersForAutoStartAsync(DateTime now, CancellationToken ct = default);
        Task<order_request?> GetRequestWithTrackingAsync(int requestId, CancellationToken ct = default);
        Task<order_request?> GetRequestWithTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<quote?> GetQuoteWithTrackingByIdAsync(int quoteId, CancellationToken ct = default);
        Task<int?> GetQuoteIdByRequestAndEstimateAsync(int requestId, int estimateId, CancellationToken ct = default);

        // ===================== task =====================
        Task<task?> GetTaskWithTrackingAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetGroupTaskWithTrackingAsync(int taskId, CancellationToken ct = default);
        Task<List<task_link>> GetActiveTaskLinksByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task>> GetUnfinishedTasksBeforeSeqAsync(int prodId, int seqNum, CancellationToken ct = default);
        Task<List<task_link>> GetOtherLinksBySingleProdIdAsync(int singleProdId, int excludeGroupTaskId, CancellationToken ct = default);
        Task<Dictionary<int, task>> GetTasksWithProcessByIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<bool> HasAllocatedQtyAsync(int groupTaskId, int orderId, string processCode, CancellationToken ct = default);
        Task<List<task>> GetTasksWithTrackingByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<List<task>> GetTasksWithTrackingByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<int> CountTasksByProdIdAsync(int prodId, CancellationToken ct = default);

        // ===================== task_link / task_qty / task_log =====================
        Task<List<task_link>> GetTaskLinksByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task_qty>> GetTaskQtysByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task_log>> GetTaskLogsByTaskIdAsync(int taskId, CancellationToken ct = default);

        // ===================== material / sub product =====================
        Task<sub_product?> GetSubProductByCodeAsync(string code, CancellationToken ct = default);
        Task<List<sub_product>> GetSubProductsWithTrackingByCodesAsync(IEnumerable<string> codes, CancellationToken ct = default);

        // ===================== masters =====================
        Task<List<estimate_config>> GetEstimateConfigsAsync(CancellationToken ct = default);
        Task<List<machine>> GetMachinesAsync(CancellationToken ct = default);
        Task<List<product_type>> GetProductTypesAsync(CancellationToken ct = default);

        // ===================== shaped / aggregate reads =====================
        Task<List<ProductionDueRow>> GetDueScheduledProductionsAsync(DateTime now, CancellationToken ct = default);
        Task<ProductionPlanningRow?> GetPlanningRowByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<production>> GetOpenNonGroupProductionsByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<int?> GetLatestOpenProductionIdByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<bool> HasTasksAsync(int prodId, CancellationToken ct = default);
        Task<int> GetProductTypeIdByCodeAsync(string? productTypeCode, CancellationToken ct = default);
        Task<order_item?> GetFirstOrderItemAsync(int orderId, CancellationToken ct = default);

        // ===================== dependency validation helpers =====================
        Task<task?> GetTaskWithProcessAndProdAsync(int taskId, CancellationToken ct = default);
        Task<bool> SubProductExistsAsync(int subProductId, CancellationToken ct = default);
        Task<string?> GetFirstTaskProcessCodeAsync(int prodId, CancellationToken ct = default);
        Task<List<string?>> GetProductionProcessCodesAsync(int prodId, CancellationToken ct = default);
        Task<task?> GetFirstTaskWithProcessByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<string?> GetSubProductProductProcessAsync(int subProductId, CancellationToken ct = default);
        Task<List<task>> GetUnfinishedPreviousTasksAsync(task currentTask, CancellationToken ct = default);
        Task<List<PreviousStageTaskRef>> GetPreviousStageCandidateTasksAsync(int orderId, CancellationToken ct = default);
        Task<ProductionSummaryRow?> GetProductionSummaryByIdAsync(int prodId, CancellationToken ct = default);
        Task<List<int>> GetProdOrderOrderIdsAsync(int prodId, CancellationToken ct = default);
        Task<string?> GetFirstOrderItemProcessAsync(int orderId, CancellationToken ct = default);

        // ===================== scheduling writes (tracked) =====================
        Task<decimal?> GetMinStartWaitHoursAsync(CancellationToken ct = default);
        Task<List<string>> GetDefaultProcessCodesByProductTypeAsync(int productTypeId, CancellationToken ct = default);
        Task<order> GetOrderForUpdateLockedAsync(int orderId, CancellationToken ct = default);
        Task<production?> GetOpenProductionByIdAsync(int prodId, CancellationToken ct = default);
        Task<production?> GetLatestSingleOpenProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default);
        Task<production?> GetLatestOpenProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default);
        Task<order?> GetOrderTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<order>> GetOrdersByIdsTrackingAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<List<task>> GetTasksTrackingByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<order_request?> GetRequestTrackingAsync(int orderRequestId, CancellationToken ct = default);
        Task<int?> GetProductTypeIdByExactCodeAsync(string? code, CancellationToken ct = default);
        Task<List<ProductTypeProcessRow>> GetProcessCodesWithIdByProductTypeAsync(int productTypeId, CancellationToken ct = default);
        Task<List<machine>> GetActiveMachinesByCodeAsync(string machineCode, CancellationToken ct = default);
        Task<List<machine>> GetActiveMachinesByProcessCodeAsync(string processCode, CancellationToken ct = default);
        Task<List<machine>> GetActiveMachinesAsync(CancellationToken ct = default);
        Task<sub_product?> GetSubProductByIdAsync(int subProductId, CancellationToken ct = default);
        Task<List<TaskBusyInterval>> GetBusyIntervalsByMachineAsync(string machineCode, CancellationToken ct = default);
        Task<bool> TaskLogExistsAsync(int taskId, string action, CancellationToken ct = default);
        Task<OrderRequestSbRow?> GetOrderRequestSchedulingRowAsync(int orderRequestId, CancellationToken ct = default);
        Task<List<GroupMemberOrderRow>> GetActiveMemberOrdersAsync(int prodId, CancellationToken ct = default);
        Task<List<QueueTailRow>> GetOlderQueueTailsAsync(int currentOrderId, DateTime currentOrderDate, CancellationToken ct = default);
        Task<List<TaskStatusRow>> GetProductionTaskSummaryAsync(int prodId, CancellationToken ct = default);
        Task<List<ProductionSummaryRow>> GetProductionsByOrderIdExcludingAsync(int orderId, int excludeProdId, CancellationToken ct = default);
        Task<ProductionPlanningInfo?> GetLatestProductionPlanningInfoAsync(int orderId, CancellationToken ct = default);
        Task<string?> GetSubProductProcessBySubProductIdAsync(int subProductId, CancellationToken ct = default);
        Task<est_plan?> GetEstimatePlanningInfoAsync(int estimateId, CancellationToken ct = default);

        // ===================== generic read helpers (production execution) =====================
        Task<List<ProductionFullRow>> GetProductionsByOrderIdNoTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<TaskLogRow>> GetTaskLogRowsByProdIdAsync(int prodId, string? action, CancellationToken ct = default);
        Task<List<StockMoveRow>> GetStockMoveRowsByReferenceAsync(IEnumerable<string>? references, CancellationToken ct = default);
        Task<decimal> GetOrderItemQtyAsync(int orderId, CancellationToken ct = default);
        Task<string?> GetOrderItemProcessCsvAsync(int orderId, CancellationToken ct = default);
        Task<int?> GetOrderItemProductTypeIdAsync(int orderId, CancellationToken ct = default);
        Task<string?> GetProductTypeCodeByIdAsync(int productTypeId, CancellationToken ct = default);
        Task<string?> GetProductTypeNameByIdAsync(int productTypeId, CancellationToken ct = default);
        Task<Dictionary<int, string?>> GetProductTypeNamesByIdsAsync(IEnumerable<int> productTypeIds, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);
        Task<string?> GetSubProductProcessByIdAsync(int subProductId, CancellationToken ct = default);
        Task<List<product_type_process>> GetProductTypeProcessEntitiesAsync(int productTypeId, CancellationToken ct = default);
        Task<List<task_qty>> GetTaskQtysByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<int>> GetTaskIdsHavingLogsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<List<TaskLogRow>> GetTaskLogsByTaskIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<List<production>> GetProductionsByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<string?> GetProductionCodeByIdAsync(int prodId, CancellationToken ct = default);
        Task<List<task>> GetTasksWithProcessTrackingByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<List<task>> GetTasksWithProcessTrackingByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task AddTaskAsync(task entity);
        Task AddTaskLinkAsync(task_link entity);
        Task<task?> GetPreviousTaskWithProcessAsync(int prodId, int excludeTaskId, int beforeSeq, CancellationToken ct = default);
        Task<List<TaskProcessCodeEntityRow>> GetTasksWithProcessTrackedByProdIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<List<DateTime>> GetDeliveryDatesByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<production?> GetProductionByProdIdAndOrderIdNoTrackingAsync(int prodId, int orderId, CancellationToken ct = default);
        Task<List<int>> GetGroupableSingleOrderIdsAsync(CancellationToken ct = default);
        Task<List<int>> GetAlreadyGroupedOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<List<GroupMemberOrderDtoRow>> GetActiveMemberOrdersForGroupAsync(int groupProdId, CancellationToken ct = default);
        Task<List<GroupTaskQtyAllocationRow>> GetTaskQtyAllocationsAsync(IEnumerable<int> groupTaskIds, CancellationToken ct = default);
        Task<List<string>> GetFinishedSubProductProcessCodesAsync(int singleProdId, CancellationToken ct = default);
        Task<Dictionary<int, production>> GetProductionsDictByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<List<GroupSplitProductionRow>> GetSplitProductionsAfterGroupAsync(IEnumerable<int> orderIds, DateTime? groupEnd, CancellationToken ct = default);
        Task<List<TaskConfirmSubRow>> GetTaskConfirmSubRowsAsync(int singleProdId, CancellationToken ct = default);
        Task<List<PreviousStageTaskRef>> GetDirectPreviousProcessTasksAsync(int orderId, CancellationToken ct = default);
        Task<List<PreviousStageTaskRef>> GetLinkedGroupPreviousProcessTasksAsync(int orderId, CancellationToken ct = default);
        Task<Dictionary<int, string?>> GetNormalizedProdMethodMapAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<List<ProdMethodTaskRow>> GetProdMethodTaskRowsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<List<OrderSingleProdItemRow>> GetOrderSingleProdItemRowsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<List<product_type_process>> GetProductTypeProcessStepsAsync(int productTypeId, CancellationToken ct = default);
        Task<List<machine>> GetActiveMachinesNoTrackingAsync(CancellationToken ct = default);
        Task<List<TaskBusyInterval>> GetUnfinishedBusyIntervalsByMachineAsync(string machineCodeUpper, CancellationToken ct = default);

        // ===================== TaskScan (luồng QR) =====================
        Task<task?> GetTaskWithProdAndProcessNoTrackingAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetNextTaskBySequenceNoTrackingAsync(int currentTaskId, int? prodId, CancellationToken ct = default);
        Task<decimal> SumActiveTaskLinkPlanQtyAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task_link>> GetActiveTaskLinksOrderedAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task_link>> GetActiveTaskLinksTrackingAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<task_link>> GetActiveTaskLinksNoTrackingAsync(int groupTaskId, CancellationToken ct = default);
        Task<List<material>> GetMaterialsByCodesAsync(IEnumerable<string?> codes, CancellationToken ct = default);
        Task<material?> GetMaterialByCodeTrackingAsync(string code, CancellationToken ct = default);
        Task<material?> GetMaterialByCodeNoTrackingAsync(string code, CancellationToken ct = default);
        Task AddSubProductAsync(sub_product entity);
        Task AddStockMoveAsync(stock_move entity);
        void RemoveTaskQtys(IEnumerable<task_qty> rows);
        void RemoveSubProducts(IEnumerable<sub_product> rows);
        void RemoveTaskLogs(IEnumerable<task_log> rows);
        Task<List<material>> GetAllMaterialsNoTrackingAsync(CancellationToken ct = default);
        Task<List<material>> GetMaterialsByIdsTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default);
        Task<List<material>> GetMaterialsByIdsNoTrackingAsync(IEnumerable<int> materialIds, CancellationToken ct = default);
        Task<material?> GetMaterialByIdTrackingAsync(decimal materialId, CancellationToken ct = default);
        Task<material?> GetMaterialByIdNoTrackingAsync(int materialId, CancellationToken ct = default);
        Task<machine?> GetActiveMachineByCodeTrackingAsync(string machineCode, CancellationToken ct = default);
        Task<sub_product?> GetSubProductBySourceTaskIdTrackingAsync(int taskId, CancellationToken ct = default);
        Task<List<task_qty>> GetTaskQtysTrackingByGroupTaskIdAsync(int groupTaskId, CancellationToken ct = default);
        Task<decimal?> GetLatestGroupQtyGoodAsync(int orderId, string processCodeUpper, CancellationToken ct = default);
        Task<List<task>> GetTasksWithProcessTrackingByIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<List<task_link>> GetActiveTaskLinksByTaskIdNotDoneAsync(int groupTaskId, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateByRequestAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);
        Task<string?> GetOrderItemProcessCsvNoTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<estimate_config>> GetPlanningConfigsAsync(CancellationToken ct = default);
        List<estimate_config> GetPlanningConfigs();
        Task<production_calendar?> GetCalendarByDateAsync(DateTime date, CancellationToken ct = default);
        production_calendar? GetCalendarByDate(DateTime date);

    /// <summary>
    /// Nạp trước danh sách ngày lễ / ngày nghỉ đã cấu hình trong khoảng [fromDate, toDate] (bao gồm 2 đầu).
    /// Giúp scheduler tránh 1 roundtrip DB cho mỗi lần kiểm tra một ngày.
    /// </summary>
    Task<List<production_calendar>> GetCalendarRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken ct = default);
        Task<order?> GetOrderNoTrackingAsync(int orderId, CancellationToken ct = default);
        Task<user?> GetUserByUsernameAsync(string username, CancellationToken ct = default);
        Task AddUsersAsync(IEnumerable<user> users);
        Task<List<string?>> GetProdMethodsByIdsAsync(IEnumerable<int> prodIds, CancellationToken ct = default);
        Task<bool> TaskExistsAsync(int taskId, CancellationToken ct = default);
        Task<TaskLiteRow?> GetTaskLiteAsync(int taskId, CancellationToken ct = default);
        Task<List<task>> GetAllTasksLiteAsync(CancellationToken ct = default);
        Task<order_request?> GetRequestByIdAsync(int requestId, CancellationToken ct = default);
        Task<cost_estimate?> GetActiveEstimateByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<payment?> GetLatestPendingPayOsPaymentByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<quote?> GetQuoteTrackingByIdRequestEstimateAsync(int quoteId, int orderRequestId, int estimateId, CancellationToken ct = default);
        Task<quote?> GetLatestQuoteTrackingAsync(int orderRequestId, int estimateId, CancellationToken ct = default);
        Task AddQuoteAsync(quote entity);
        Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action);
        Task<cost_estimate?> GetEstimateWithTrackingForPaymentAsync(int estimateId, int orderRequestId, CancellationToken ct = default);
        Task<production?> GetLatestProductionByOrderIdTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<task>> GetTasksWithProcessNoTrackingByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<bool> IsGroupTaskByTaskIdAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetTaskWithProdNoTrackingAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetTaskWithProcessTrackingAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetTaskWithProcessNoTrackingAsync(int taskId, CancellationToken ct = default);
        Task<task?> GetPreviousGroupTaskAsync(int prodId, int excludeTaskId, int beforeSeq, CancellationToken ct = default);
        Task<SubProductOrderShapeRow?> GetSubProductOrderShapeAsync(int orderId, CancellationToken ct = default);
        Task<List<string?>> GetProcessCodesByProdIdOrderedAsync(int prodId, CancellationToken ct = default);
        Task<List<int>> GetActiveMemberOrderIdsAsync(int prodId, CancellationToken ct = default);
        Task<List<order_request>> GetRequestsByOrderIdDescAsync(int orderId, CancellationToken ct = default);
        Task<decimal?> GetLatestRequestQuantityAsync(int orderId, CancellationToken ct = default);
        Task<decimal?> GetProdOrderQtyAsync(int prodId, int orderId, CancellationToken ct = default);
        Task<List<task>> GetStartableCandidateTasksAsync(int prodId, CancellationToken ct = default);
        Task<decimal?> GetLatestFinishedQtyGoodAsync(int taskId, CancellationToken ct = default);
        Task<List<int>> GetTaskIdsByOrderAndProcessAsync(int orderId, string processCodeUpper, CancellationToken ct = default);
        Task<List<int>> GetTaskIdsByProdAndProcessAsync(int prodId, string processCodeUpper, CancellationToken ct = default);
        Task<List<FinishedLogRow>> GetFinishedLogRowsByTaskIdsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<List<TaskFlowRefRow>> GetTaskFlowRefItemsByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<List<FinishedUsageLogRow>> GetFinishedMaterialUsageLogsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<bool> AnyTaskLogExistsAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<List<task_log>> GetFinishedLogsTrackingAsync(int taskId, CancellationToken ct = default);
        Task<List<order_request>> GetRequestsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<int>> GetNonCancelledMemberOrderIdsAsync(int prodId, CancellationToken ct = default);
        Task<List<task>> GetDownstreamTasksAsync(IEnumerable<int> prodIds, int afterSeq, CancellationToken ct = default);
        Task<List<sub_product>> GetPendingSubProductsBySourceTaskAsync(int taskId, IReadOnlyCollection<int> finishLogIds, CancellationToken ct = default);
        Task<production?> GetProductionByProdIdAndOrderIdTrackingAsync(int prodId, int orderId, CancellationToken ct = default);
        Task<production?> GetLatestSingleSubProductionByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<List<task>> GetSubProductTakenTasksTrackingAsync(int prodId, CancellationToken ct = default);
        Task<List<task_log>> GetSubProductAutoFinishLogsTrackingAsync(IEnumerable<int> taskIds, CancellationToken ct = default);
        Task<bool> HasRealFinishLogAsync(int taskId, CancellationToken ct = default);
        Task<bool> HasSubProductAutoLogAsync(int taskId, CancellationToken ct = default);
        Task<List<material>> GetAllMaterialsTrackingAsync(CancellationToken ct = default);
        Task<List<sub_product>> GetCompatibleSubProductCandidatesAsync(int productTypeId, int? width, int? length, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateWithTrackingAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);
        Task<production?> GetLatestPendingSingleShellByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<int?> GetProductTypeIdByCodeOrNameAsync(string codeOrName, CancellationToken ct = default);
        Task<DateTime?> GetMaxPlannedEndTimeAsync(int prodId, CancellationToken ct = default);
        Task<DateTime?> GetMinPlannedStartTimeAsync(int prodId, CancellationToken ct = default);
        Task<List<prod_order>> GetActiveProdOrdersTrackingAsync(int prodId, CancellationToken ct = default);
        Task<bool> ExistsOutboundStockMoveAsync(string refDoc, CancellationToken ct = default);
        Task<List<bom>> GetBomsTrackingByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<bool> ExistsOutboundSubProductStockMoveAsync(string refDoc, int subProductId, CancellationToken ct = default);
        Task<sub_product?> GetSubProductEntityByIdNoTrackingAsync(int subProductId, CancellationToken ct = default);
        Task<List<stock_move>> GetOutboundStockMovesAsync(string refDoc, CancellationToken ct = default);
        Task<List<production>> GetNonCancelledSplitProductionsByOrderIdsAsync(IEnumerable<int> orderIds, CancellationToken ct = default);
        Task<string?> GetActiveGroupIssueFileByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<string?> GetOrderStatusTextAsync(int orderId, CancellationToken ct = default);
        Task<bool> IsOrderProcessFinishedByDirectTaskAsync(int orderId, string processCodeUpper, CancellationToken ct = default);
        Task<bool> IsOrderProcessFinishedByGroupTaskAsync(int orderId, string processCodeUpper, CancellationToken ct = default);
        Task<List<SubProductionRefRow>> GetSubProductionsWithSubIdByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<bool> ExistsSubProductIssueAsync(int prodId, int subProductId, CancellationToken ct = default);
        Task<OrderContractBaseRow?> GetOrderContractBaseAsync(int orderId, CancellationToken ct = default);
        Task<List<RequestContractRow>> GetRequestContractRowsAsync(int orderId, CancellationToken ct = default);
        Task<List<int>> GetEstimateIdsByQuoteIdsAsync(IEnumerable<int> quoteIds, CancellationToken ct = default);
        Task<List<ContractEstimateRow>> GetContractEstimateRowsAsync(IEnumerable<int> requestIds, IEnumerable<int> estimateIds, CancellationToken ct = default);
        Task<cost_estimate?> GetAcceptedOrLatestEstimateByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<int?> GetLatestRequestQuantityValueAsync(int orderId, CancellationToken ct = default);
        Task<decimal> SumEstimateProcessCostAsync(int estimateId, IReadOnlyCollection<string> processCodesUpper, CancellationToken ct = default);
        Task<List<ProcessCodeRow>> GetProcessCodesByProductTypeIdAsync(int productTypeId, CancellationToken ct = default);
        Task<List<MaterialStockRow>> GetMaterialStockRowsAsync(IEnumerable<string>? codes, CancellationToken ct = default);
        Task<List<MachineCapacityRow>> GetMachineCapacityRowsAsync(CancellationToken ct = default);
        Task<List<CostEstimateRow>> GetEstimateRowsByRequestIdAsync(int orderRequestId, CancellationToken ct = default);
        Task<List<ProcessCostRow>> GetProcessCostRowsAsync(int estimateId, CancellationToken ct = default);
        Task<List<SubProductStockRow>> GetSubProductStockRowsAsync(int productTypeId, CancellationToken ct = default);
        Task<List<BomMaterialRow>> GetBomMaterialRowsAsync(int orderId, CancellationToken ct = default);
        Task<order_item?> GetFirstOrderItemTrackingAsync(int orderId, CancellationToken ct = default);
        Task<List<TaskProcessStatusRow>> GetTasksWithProcessCodesByProdIdAsync(int prodId, CancellationToken ct = default);
        Task<sub_product?> GetSubProductEntityByIdTrackingAsync(int subProductId, CancellationToken ct = default);
        Task<sub_product?> GetSubProductEntityWithTypeByIdTrackingAsync(int subProductId, CancellationToken ct = default);
        Task<List<BomReadinessRow>> GetBomReadinessRowsAsync(int orderId, int? overrideOrderQty, CancellationToken ct = default);
        Task<string?> GetEstimateProcessCsvAsync(int orderRequestId, int? acceptedEstimateId, CancellationToken ct = default);
        Task<List<machine>> GetActiveMachinesOrderedByProcessAsync(CancellationToken ct = default);
    }
}
