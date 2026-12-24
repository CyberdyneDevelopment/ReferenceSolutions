using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtlJobs.Endpoints.Logging;

/// <summary>
/// MessageLogging for ETL Server operations.
/// EventId range: 10100-10349
/// </summary>
[ExcludeFromCodeCoverage]
[MessageLoggingTypeCode("FDW")]
public static partial class EtlServerLog
{
    [MessageLogging(
        EventId = 10100,
        Level = LogLevel.Information,
        Message = "Job '{jobId}' triggered by {triggerSource}")]
    public static partial IGenericMessage JobTriggered(ILogger logger, string jobId, string triggerSource);

    [MessageLogging(
        EventId = 10101,
        Level = LogLevel.Information,
        Message = "Job '{jobId}' started, pipeline '{pipelineName}'")]
    public static partial IGenericMessage JobStarted(ILogger logger, string jobId, string pipelineName);

    [MessageLogging(
        EventId = 10102,
        Level = LogLevel.Information,
        Message = "Job '{jobId}' completed successfully in {duration}ms")]
    public static partial IGenericMessage JobCompleted(ILogger logger, string jobId, long duration);

    [MessageLogging(
        EventId = 10103,
        Level = LogLevel.Error,
        Message = "Job '{jobId}' failed: {error}")]
    public static partial IGenericMessage JobFailed(ILogger logger, Exception ex, string jobId, string error);

    [MessageLogging(
        EventId = 10110,
        Level = LogLevel.Debug,
        Message = "Pipeline '{pipelineName}' execution started")]
    public static partial IGenericMessage PipelineExecutionStarted(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 10111,
        Level = LogLevel.Debug,
        Message = "Pipeline '{pipelineName}' step '{stepName}' completed")]
    public static partial IGenericMessage PipelineStepCompleted(ILogger logger, string pipelineName, string stepName);

    [MessageLogging(
        EventId = 10112,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineName}' execution completed, {rowsProcessed} rows processed")]
    public static partial IGenericMessage PipelineExecutionCompleted(ILogger logger, string pipelineName, int rowsProcessed);

    [MessageLogging(
        EventId = 10120,
        Level = LogLevel.Debug,
        Message = "Trigger source '{sourceName}' registered")]
    public static partial IGenericMessage TriggerSourceRegistered(ILogger logger, string sourceName);

    [MessageLogging(
        EventId = 10130,
        Level = LogLevel.Warning,
        Message = "Job '{jobId}' not found")]
    public static partial IGenericMessage JobNotFound(ILogger logger, string jobId);

    // API Client methods (10200-10209)

    [MessageLogging(
        EventId = 10200,
        Level = LogLevel.Warning,
        Message = "API call to '{endpoint}' failed with status {statusCode}")]
    public static partial IGenericMessage ApiCallFailed(ILogger logger, string endpoint, int statusCode);

    [MessageLogging(
        EventId = 10201,
        Level = LogLevel.Warning,
        Message = "API response from '{endpoint}' was empty")]
    public static partial IGenericMessage ApiResponseEmpty(ILogger logger, string endpoint);

    [MessageLogging(
        EventId = 10202,
        Level = LogLevel.Error,
        Message = "API call to '{endpoint}' threw exception: {error}")]
    public static partial IGenericMessage ApiCallException(ILogger logger, string endpoint, string error);

    // Pipeline phases (10210-10219)

    [MessageLogging(
        EventId = 10210,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineName}' started")]
    public static partial IGenericMessage PipelineStarted(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 10211,
        Level = LogLevel.Debug,
        Message = "Extracting from API endpoint: {endpoint}")]
    public static partial IGenericMessage ExtractingFromApi(ILogger logger, string endpoint);

    [MessageLogging(
        EventId = 10212,
        Level = LogLevel.Information,
        Message = "Extract completed: {count} records")]
    public static partial IGenericMessage ExtractCompleted(ILogger logger, int count);

    [MessageLogging(
        EventId = 10213,
        Level = LogLevel.Error,
        Message = "Extract failed for pipeline '{pipelineName}'")]
    public static partial IGenericMessage ExtractFailed(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 10214,
        Level = LogLevel.Information,
        Message = "Transform completed: {transformed} records, {filtered} filtered")]
    public static partial IGenericMessage TransformCompleted(ILogger logger, int transformed, int filtered);

    [MessageLogging(
        EventId = 10215,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineName}' completed: {records} records in {seconds:F2}s")]
    public static partial IGenericMessage PipelineCompleted(ILogger logger, string pipelineName, int records, double seconds);

    [MessageLogging(
        EventId = 10216,
        Level = LogLevel.Warning,
        Message = "Pipeline '{pipelineName}' was cancelled")]
    public static partial IGenericMessage PipelineCancelled(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 10217,
        Level = LogLevel.Error,
        Message = "Pipeline '{pipelineName}' failed: {error}")]
    public static partial IGenericMessage PipelineFailed(ILogger logger, string pipelineName, string error);

    // Repository operations (10220-10239)

    [MessageLogging(
        EventId = 10220,
        Level = LogLevel.Debug,
        Message = "Creating execution record for pipeline '{pipelineName}'")]
    public static partial IGenericMessage ExecutionRecordCreating(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 10221,
        Level = LogLevel.Information,
        Message = "Execution record '{executionId}' created for pipeline '{pipelineName}'")]
    public static partial IGenericMessage ExecutionRecordCreated(ILogger logger, Guid executionId, string pipelineName);

    [MessageLogging(
        EventId = 90003,
        Level = LogLevel.Error,
        Message = "Failed to create execution record for pipeline '{pipelineName}': {error}",
        ClientMessage = "The execution record could not be created",
        TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    public static partial IGenericMessage ExecutionRecordCreateFailed(ILogger logger, Exception ex, string pipelineName, string error);

    [MessageLogging(
        EventId = 10223,
        Level = LogLevel.Debug,
        Message = "Completing execution record '{executionId}' with status '{status}'")]
    public static partial IGenericMessage ExecutionRecordCompleting(ILogger logger, Guid executionId, string status);

    [MessageLogging(
        EventId = 10224,
        Level = LogLevel.Information,
        Message = "Execution record '{executionId}' completed with status '{status}'")]
    public static partial IGenericMessage ExecutionRecordCompleted(ILogger logger, Guid executionId, string status);

    [MessageLogging(
        EventId = 10225,
        Level = LogLevel.Error,
        Message = "Failed to complete execution record '{executionId}': {error}")]
    public static partial IGenericMessage ExecutionRecordCompleteFailed(ILogger logger, Exception ex, Guid executionId, string error);

    [MessageLogging(
        EventId = 10226,
        Level = LogLevel.Warning,
        Message = "Execution record '{executionId}' not found")]
    public static partial IGenericMessage ExecutionRecordNotFound(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10227,
        Level = LogLevel.Error,
        Message = "Failed to get execution record '{executionId}': {error}")]
    public static partial IGenericMessage ExecutionRecordGetFailed(ILogger logger, Exception ex, Guid executionId, string error);

    // Why 10228 is not reused: ControlDb was purged from the framework, and this logged a
    // connection this server never makes. The number stays retired so a historical log line
    // cannot be confused with something new.

    // Background execution (10240-10249)

    [MessageLogging(
        EventId = 10240,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineName}' execution queued with ID '{executionId}'")]
    public static partial IGenericMessage PipelineExecutionQueued(ILogger logger, string pipelineName, Guid executionId);

    [MessageLogging(
        EventId = 10241,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineName}' execution '{executionId}' succeeded in {durationMs}ms")]
    public static partial IGenericMessage PipelineExecutionSucceeded(ILogger logger, string pipelineName, Guid executionId, long durationMs);

    [MessageLogging(
        EventId = 10242,
        Level = LogLevel.Error,
        Message = "Pipeline '{pipelineName}' execution '{executionId}' failed: {error}")]
    public static partial IGenericMessage PipelineExecutionFailed(ILogger logger, Exception ex, string pipelineName, Guid executionId, string error);

    // Endpoint trace events (10250-10259)

    [MessageLogging(
        EventId = 10251,
        Level = LogLevel.Trace,
        Message = "Job status request received for execution '{executionId}'")]
    public static partial IGenericMessage JobStatusRequestReceived(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10260,
        Level = LogLevel.Error,
        Message = "Operation failed with no error message")]
    public static partial IGenericMessage OperationFailedNoMessage(ILogger logger);

    // Unified trigger endpoint (10261-10269)

    [MessageLogging(
        EventId = 10261,
        Level = LogLevel.Trace,
        Message = "Unified trigger request received: type='{type}' name='{name}' id='{id}'")]
    public static partial IGenericMessage UnifiedTriggerRequestReceived(ILogger logger, string type, string? name, Guid? id);

    [MessageLogging(
        EventId = 10262,
        Level = LogLevel.Information,
        Message = "Project '{projectName}' queued for execution, executionId='{executionId}'")]
    public static partial IGenericMessage ProjectExecutionQueued(ILogger logger, string projectName, Guid executionId);

    [MessageLogging(
        EventId = 10263,
        Level = LogLevel.Information,
        Message = "Execution '{executionId}' created in AwaitingApproval state for '{name}'")]
    public static partial IGenericMessage ExecutionAwaitingApproval(ILogger logger, Guid executionId, string name);

    [MessageLogging(
        EventId = 10264,
        Level = LogLevel.Warning,
        Message = "Unified trigger queue full for type='{type}' name='{name}'")]
    public static partial IGenericMessage UnifiedTriggerQueueFull(ILogger logger, string type, string name);

    [MessageLogging(
        EventId = 30004,
        Level = LogLevel.Warning,
        Message = "Project name='{projectName}' id='{projectId}' not found for trigger",
        ClientMessage = "Project name='{projectName}' id='{projectId}' was not found")]
    public static partial IGenericMessage ProjectNotFoundForTrigger(ILogger logger, string? projectName, Guid? projectId);

    [MessageLogging(
        EventId = 10266,
        Level = LogLevel.Warning,
        Message = "Unknown trigger type '{type}'; must be a registered ExecutionItemType name")]
    public static partial IGenericMessage UnknownTriggerType(ILogger logger, string type);

    /// <summary>
    /// Logs a pipeline the caller cannot resolve for a trigger. The reason follows the colon only when the lookup gave one:
    /// a pipeline that does not exist gives none, and a message that ends in a bare colon reads as a cut-off sentence (FDW-1150).
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pipelineName">The name the trigger stated.</param>
    /// <param name="reason">Why the lookup failed, or null or blank when it gave no reason.</param>
    /// <returns>The logged message.</returns>
    public static IGenericMessage PipelineNotFoundForTrigger(ILogger logger, string pipelineName, string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? PipelineNotFoundForTriggerWithoutReason(logger, pipelineName)
            : PipelineNotFoundForTriggerWithReason(logger, pipelineName, reason);

    [MessageLogging(
        EventId = 30002,
        Level = LogLevel.Warning,
        Message = "Pipeline '{pipelineName}' not found for trigger: {reason}",
        ClientMessage = "Pipeline '{pipelineName}' was not found",
        TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    internal static partial IGenericMessage PipelineNotFoundForTriggerWithReason(ILogger logger, string pipelineName, string reason);

    [MessageLogging(
        EventId = 30003,
        Level = LogLevel.Warning,
        Message = "Pipeline '{pipelineName}' not found for trigger",
        ClientMessage = "Pipeline '{pipelineName}' was not found")]
    internal static partial IGenericMessage PipelineNotFoundForTriggerWithoutReason(ILogger logger, string pipelineName);

    [MessageLogging(
        EventId = 20004,
        Level = LogLevel.Warning,
        Message = "Trigger for name='{name}' id='{id}' states no TriggerSource; it must name a registered JobTriggerSourceTypes member",
        ClientMessage = "The trigger states no trigger source; it must name a registered trigger source")]
    public static partial IGenericMessage TriggerSourceMissing(ILogger logger, string? name, Guid? id);

    [MessageLogging(
        EventId = 20003,
        Level = LogLevel.Warning,
        Message = "A pipeline trigger must name the pipeline by exactly one of its id or its name",
        ClientMessage = "A pipeline trigger must name the pipeline by exactly one of its id or its name")]
    public static partial IGenericMessage PipelineNameRequiredForTrigger(ILogger logger);

    [MessageLogging(
        EventId = 20005,
        Level = LogLevel.Warning,
        Message = "Trigger for name='{name}' id='{id}' states TestRowsPerSource, but only a pipeline can be a test run",
        ClientMessage = "TestRowsPerSource applies to a pipeline only; only a pipeline can be a test run")]
    public static partial IGenericMessage TestRunOnlyForPipeline(ILogger logger, string? name, Guid? id);

    [MessageLogging(
        EventId = 20006,
        Level = LogLevel.Warning,
        Message = "Trigger for name='{name}' id='{id}' states TimeoutSeconds, but only a pipeline run takes a time limit",
        ClientMessage = "TimeoutSeconds applies to a pipeline run only; only a pipeline run takes a time limit")]
    public static partial IGenericMessage TimeoutOnlyForPipeline(ILogger logger, string? name, Guid? id);

    /// <summary>
    /// Logs a pipeline start refused for what its caller gave, before the run was recorded (FDW-6520). No item or history row exists for such a start, so
    /// this line is how an operator finds a refused scheduled fire: it names the pipeline, the trigger source and the refusal.
    /// </summary>
    [MessageLogging(
        EventId = 20007,
        Level = LogLevel.Warning,
        Message = "Pipeline '{pipelineName}' start refused for a {triggerSource} trigger, and no run was recorded: {refusalCode} {reason}")]
    public static partial IGenericMessage PipelineStartRefused(ILogger logger, string pipelineName, string triggerSource, string? refusalCode, string reason);

    /// <summary>
    /// Logs a start a service caller relays without a tenant (FDW-8673): a relayed start is judged as the tenant it relays, so one that relays none is refused before it is
    /// judged, as the tracker would refuse its record.
    /// </summary>
    [MessageLogging(
        EventId = 20008,
        Level = LogLevel.Warning,
        Message = "Pipeline '{pipelineName}' was started by a caller with no tenant of its own, and the request relays no tenant, so the start cannot be judged and is refused",
        ClientMessage = "A start by a service caller must state the tenant it runs in",
        TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    public static partial IGenericMessage RelayedStartStatesNoTenant(ILogger logger, string pipelineName);

    // Execution control endpoints (10270-10279)

    [MessageLogging(
        EventId = 10270,
        Level = LogLevel.Trace,
        Message = "Cancel execution request received for '{executionId}'")]
    public static partial IGenericMessage CancelExecutionRequestReceived(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10271,
        Level = LogLevel.Information,
        Message = "Execution '{executionId}' cancelled")]
    public static partial IGenericMessage ExecutionCancelled(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10272,
        Level = LogLevel.Trace,
        Message = "Approve execution request received for '{executionId}'")]
    public static partial IGenericMessage ApproveExecutionRequestReceived(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10273,
        Level = LogLevel.Information,
        Message = "Execution '{executionId}' approved and enqueued")]
    public static partial IGenericMessage ExecutionApprovedAndEnqueued(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10274,
        Level = LogLevel.Warning,
        Message = "Execution '{executionId}' not in AwaitingApproval state, cannot approve")]
    public static partial IGenericMessage ExecutionNotAwaitingApproval(ILogger logger, Guid executionId);

    [MessageLogging(
        EventId = 10275,
        Level = LogLevel.Trace,
        Message = "Execution status request received for '{executionId}'")]
    public static partial IGenericMessage ExecutionStatusRequestReceived(ILogger logger, Guid executionId);

    // Project CRUD (10280-10289)

    [MessageLogging(
        EventId = 10280,
        Level = LogLevel.Trace,
        Message = "Create project request received: '{name}'")]
    public static partial IGenericMessage CreateProjectRequestReceived(ILogger logger, string name);

    [MessageLogging(
        EventId = 10281,
        Level = LogLevel.Information,
        Message = "Project '{name}' created with id='{id}'")]
    public static partial IGenericMessage ProjectCreated(ILogger logger, string name, Guid id);

    [MessageLogging(
        EventId = 10282,
        Level = LogLevel.Trace,
        Message = "Update project request received for '{id}'")]
    public static partial IGenericMessage UpdateProjectRequestReceived(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10283,
        Level = LogLevel.Information,
        Message = "Project '{id}' updated")]
    public static partial IGenericMessage ProjectUpdated(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10284,
        Level = LogLevel.Trace,
        Message = "Delete project request received for '{id}'")]
    public static partial IGenericMessage DeleteProjectRequestReceived(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10285,
        Level = LogLevel.Information,
        Message = "Project '{id}' deleted")]
    public static partial IGenericMessage ProjectDeleted(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10286,
        Level = LogLevel.Warning,
        Message = "Project '{id}' not found")]
    public static partial IGenericMessage ProjectNotFound(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10287,
        Level = LogLevel.Error,
        Message = "Project save failed: {error}")]
    public static partial IGenericMessage ProjectSaveFailed(ILogger logger, Exception ex, string error);

    // Stage CRUD (10290-10299)

    [MessageLogging(
        EventId = 10290,
        Level = LogLevel.Trace,
        Message = "Create stage request received: '{name}' under project '{projectId}'")]
    public static partial IGenericMessage CreateStageRequestReceived(ILogger logger, string name, Guid projectId);

    [MessageLogging(
        EventId = 10291,
        Level = LogLevel.Information,
        Message = "Stage '{name}' created with id='{id}'")]
    public static partial IGenericMessage StageCreated(ILogger logger, string name, Guid id);

    [MessageLogging(
        EventId = 10292,
        Level = LogLevel.Warning,
        Message = "Stage '{id}' not found")]
    public static partial IGenericMessage StageNotFound(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10293,
        Level = LogLevel.Information,
        Message = "Stage '{id}' updated")]
    public static partial IGenericMessage StageUpdated(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10294,
        Level = LogLevel.Information,
        Message = "Stage '{id}' deleted")]
    public static partial IGenericMessage StageDeleted(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10295,
        Level = LogLevel.Error,
        Message = "Stage save failed: {error}")]
    public static partial IGenericMessage StageSaveFailed(ILogger logger, Exception ex, string error);

    // Step CRUD (10300-10319)

    [MessageLogging(
        EventId = 10300,
        Level = LogLevel.Trace,
        Message = "Create step request received: '{name}' under stage '{stageId}'")]
    public static partial IGenericMessage CreateStepRequestReceived(ILogger logger, string name, Guid stageId);

    [MessageLogging(
        EventId = 10301,
        Level = LogLevel.Information,
        Message = "Step '{name}' created with id='{id}'")]
    public static partial IGenericMessage StepCreated(ILogger logger, string name, Guid id);

    [MessageLogging(
        EventId = 10302,
        Level = LogLevel.Warning,
        Message = "Step '{id}' not found")]
    public static partial IGenericMessage StepNotFound(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10303,
        Level = LogLevel.Information,
        Message = "Step '{id}' updated")]
    public static partial IGenericMessage StepUpdated(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10304,
        Level = LogLevel.Information,
        Message = "Step '{id}' deleted")]
    public static partial IGenericMessage StepDeleted(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10305,
        Level = LogLevel.Error,
        Message = "Step save failed: {error}")]
    public static partial IGenericMessage StepSaveFailed(ILogger logger, Exception ex, string error);

    [MessageLogging(
        EventId = 10306,
        Level = LogLevel.Information,
        Message = "Pipeline membership added to step '{stepId}', pipelineId='{pipelineId}'")]
    public static partial IGenericMessage StepPipelineAdded(ILogger logger, Guid stepId, Guid pipelineId);

    [MessageLogging(
        EventId = 10307,
        Level = LogLevel.Information,
        Message = "Pipeline '{pipelineId}' removed from step '{stepId}'")]
    public static partial IGenericMessage StepPipelineRemoved(ILogger logger, Guid stepId, Guid pipelineId);

    [MessageLogging(
        EventId = 10308,
        Level = LogLevel.Information,
        Message = "Prerequisite added to step '{stepId}'")]
    public static partial IGenericMessage PrerequisiteAdded(ILogger logger, Guid stepId);

    [MessageLogging(
        EventId = 10309,
        Level = LogLevel.Information,
        Message = "Prerequisite '{prerequisiteId}' removed from step '{stepId}'")]
    public static partial IGenericMessage PrerequisiteRemoved(ILogger logger, Guid stepId, Guid prerequisiteId);

    // Inspect endpoints (10330-10339)

    [MessageLogging(
        EventId = 10330,
        Level = LogLevel.Trace,
        Message = "Inspect task request received for execution='{executionId}', task='{taskId}'")]
    public static partial IGenericMessage InspectTaskRequestReceived(ILogger logger, Guid executionId, Guid taskId);

    [MessageLogging(
        EventId = 10331,
        Level = LogLevel.Trace,
        Message = "Inspect edge request received for execution='{executionId}', edge='{sourceTaskId}->{targetTaskId}'")]
    public static partial IGenericMessage InspectEdgeRequestReceived(ILogger logger, Guid executionId, Guid sourceTaskId, Guid targetTaskId);

    // Lineage expand (10340-10349)

    [MessageLogging(
        EventId = 10340,
        Level = LogLevel.Trace,
        Message = "Expand lineage node request received: type='{nodeType}', id='{nodeId}'")]
    public static partial IGenericMessage ExpandLineageNodeRequestReceived(ILogger logger, string nodeType, string nodeId);

    [MessageLogging(
        EventId = 10341,
        Level = LogLevel.Warning,
        Message = "Lineage node not found: type='{nodeType}', id='{nodeId}'")]
    public static partial IGenericMessage LineageNodeNotFound(ILogger logger, string nodeType, string nodeId);

    // OrchestrationNode generic CRUD (10350-10369)

    [MessageLogging(
        EventId = 10350,
        Level = LogLevel.Trace,
        Message = "Create node request received: name='{name}', nodeType='{nodeType}'")]
    public static partial IGenericMessage CreateNodeRequestReceived(ILogger logger, string name, string nodeType);

    [MessageLogging(
        EventId = 10351,
        Level = LogLevel.Information,
        Message = "Node '{name}' created with id='{id}'")]
    public static partial IGenericMessage NodeCreated(ILogger logger, string name, Guid id);

    [MessageLogging(
        EventId = 10352,
        Level = LogLevel.Error,
        Message = "Node save failed: {error}")]
    public static partial IGenericMessage NodeSaveFailed(ILogger logger, Exception ex, string error);

    [MessageLogging(
        EventId = 10353,
        Level = LogLevel.Trace,
        Message = "Get node request received for id='{id}'")]
    public static partial IGenericMessage GetNodeRequestReceived(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10354,
        Level = LogLevel.Warning,
        Message = "Node '{id}' not found")]
    public static partial IGenericMessage NodeNotFound(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10355,
        Level = LogLevel.Trace,
        Message = "Update node request received for id='{id}'")]
    public static partial IGenericMessage UpdateNodeRequestReceived(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10356,
        Level = LogLevel.Information,
        Message = "Node '{id}' updated")]
    public static partial IGenericMessage NodeUpdated(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10357,
        Level = LogLevel.Trace,
        Message = "Delete node request received for id='{id}'")]
    public static partial IGenericMessage DeleteNodeRequestReceived(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10358,
        Level = LogLevel.Information,
        Message = "Node '{id}' deleted")]
    public static partial IGenericMessage NodeDeleted(ILogger logger, Guid id);

    [MessageLogging(
        EventId = 10359,
        Level = LogLevel.Warning,
        Message = "Node type '{nodeType}' not found in OrchestrationNodeTypes")]
    public static partial IGenericMessage NodeTypeNotFound(ILogger logger, string nodeType);

    // Non-fatal trigger lifecycle warnings (10360-10361)

    [MessageLogging(
        EventId = 10360,
        Level = LogLevel.Error,
        Message = "ETL metrics insert failed for execution '{executionId}', pipeline '{pipelineName}': {message}")]
    public static partial IGenericMessage EtlMetricsInsertFailed(ILogger logger, Guid executionId, string pipelineName, string? message);

    [MessageLogging(
        EventId = 10361,
        Level = LogLevel.Error,
        Message = "Execution Complete call failed for execution '{executionId}', pipeline '{pipelineName}': {message}")]
    public static partial IGenericMessage ExecutionCompleteFailed(ILogger logger, Guid executionId, string pipelineName, string? message);

    [MessageLogging(
        EventId = 90002,
        Level = LogLevel.Error,
        Message = "Execution '{executionId}' of project '{projectName}' could not be held for approval: {message}",
        ClientMessage = "The project execution could not be held for approval",
        TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    public static partial IGenericMessage ApprovalHoldFailed(ILogger logger, Guid executionId, string projectName, string? message);

    [MessageLogging(
        EventId = 10366,
        Level = LogLevel.Information,
        Message = "Execution '{executionId}' of pipeline '{pipelineName}' waits for approval")]
    public static partial IGenericMessage PipelineHeldForApproval(ILogger logger, Guid executionId, string pipelineName);

    /// <summary>
    /// Returns the error message from a result, logging a warning if CurrentMessage is null.
    /// </summary>
    public static string GetError(Fdw.Results.IGenericResult result, ILogger logger)
    {
        if (result.CurrentMessage != null)
        {
            return result.CurrentMessage;
        }

        OperationFailedNoMessage(logger);
        return "Operation failed with no error message";
    }

    /// <summary>Logs that the request failed: Either 'id' or 'name' must be provided.</summary>
    [MessageLogging(EventId = 20001, Level = LogLevel.Warning, Message = "Either 'id' or 'name' must be provided.", ClientMessage = "Either 'id' or 'name' must be provided.", TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    public static partial IGenericMessage UnifiedTriggerEitherIdOrNameMust(ILogger logger);

    /// <summary>Logs that Job status was not found, or is not visible to the caller.</summary>
    [MessageLogging(EventId = 30001, Level = LogLevel.Warning, Message = "Job status was not found, or is not visible to the caller", ClientMessage = "Job status was not found", TypeCode = new[] { 'E', 'T', 'L', 'S', 'E', 'R', 'V', 'E', 'R' })]
    public static partial IGenericMessage GetJobStatusJobstatusNotFound(ILogger logger);

    /// <summary>Logs that Unknown trigger type 'type'; must be a registered ExecutionItemType name.</summary>
    [MessageLogging(EventId = 20002, Level = LogLevel.Warning, Message = "Unknown trigger type '{type}'; must be a registered ExecutionItemType name", ClientMessage = "Unknown trigger type '{type}'; must be a registered ExecutionItemType name")]
    public static partial IGenericMessage UnifiedTriggerUnknownTriggerType(ILogger logger, string type);
    /// <summary>A prepared run whose request names no tenant is not handed to the pipeline layer (FDW-6131): every start names the tenant it runs for.</summary>
    [MessageLogging(
        EventId = 20360,
        Level = LogLevel.Error,
        Message = "Pipeline '{pipelineName}' (execution '{executionId}') was not started: its request names no tenant")]
    public static partial IGenericMessage StartWithoutTenant(ILogger logger, string pipelineName, Guid executionId);
}
