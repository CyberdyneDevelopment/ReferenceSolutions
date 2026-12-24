using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Projects.Abstractions;
using Fdw.Services.Etl.Projects.Execution;
using FdwReferenceEtl.Endpoints.Execution.Logging;
using FdwReferenceEtlJobs.Endpoints.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>
/// Starts a project and releases a project run held for approval (FDW-9533): the project is read by its id or its name, its run is recorded under the caller's tenant (the body's only for a caller whose token carries none),
/// and the run is held for approval when the project's policy requires it, or offered to the project queue.
/// </summary>
[TypeOption(typeof(ItemTriggers), "ProjectTrigger")]
[ExcludeFromCodeCoverage(Justification = "Covered by ItemTriggers.feature; the generator's members are not.")]
public sealed class ProjectItemTrigger : ItemTriggerBase
{
    private const string ProjectNameParameter = "ProjectName";

    /// <summary>Initializes a new instance of the <see cref="ProjectItemTrigger"/> class.</summary>
    public ProjectItemTrigger()
        : base("ProjectTrigger", ExecutionItemTypes.Project.Name, ExecutionItemTypes.Project.Name)
    {
    }

    /// <inheritdoc />
    public override async Task<IGenericResult<UnifiedTriggerResponse>> Trigger(UnifiedTriggerRequest request, ItemTriggerContext context, CancellationToken cancellationToken = default)
    {
        var executionTracker = context.Services.GetRequiredService<IExecutionTracker>();
        var nodeProvider = context.Services.GetRequiredService<IOrchestrationNodeConfigurationProvider>();
        var policyResolver = context.Services.GetRequiredService<IEffectivePolicyResolver>();
        var projectQueue = context.Services.GetRequiredService<ProjectExecutionQueue>();
        if (string.IsNullOrWhiteSpace(request.TriggerSource))
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.TriggerSourceMissing(context.Logger, request.Name, request.Id));

        // Why refused: a test run is a property of a pipeline run; a project that ignored it would run for real.
        if (request.TestRowsPerSource is not null)
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.TestRunOnlyForPipeline(context.Logger, request.Name, request.Id));

        // Why refused (FDW-3805): the time limit is applied to a pipeline run; a project that ignored it would run with none.
        if (request.TimeoutSeconds is not null)
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.TimeoutOnlyForPipeline(context.Logger, request.Name, request.Id));

        var triggerSource = request.TriggerSource;

        // Resolve the project configuration to check approval policy. A name identifies one member of
        // the domain, so the read needs no parent to disambiguate it.
        // Why "!": HandleAsync refuses a request carrying neither Id nor Name before dispatching here.
        var projectResult = request.Id is { } projectId
            ? await nodeProvider.Get(projectId, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false)
            : await nodeProvider.Get(request.Name!, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);

        // Why Caused: a failed project read carries its own code and messages, which pass up under this message (FDW-8538).
        if (!projectResult.IsSuccess)
        {
            return GenericResult.Caused(projectResult, EtlServerLog.ProjectNotFoundForTrigger(context.Logger, request.Name, request.Id))
                .ToNewResult<UnifiedTriggerResponse>();
        }

        if (projectResult.Value is null)
        {
            return GenericResult<UnifiedTriggerResponse>.Failure(
                EtlServerLog.ProjectNotFoundForTrigger(context.Logger, request.Name, request.Id));
        }

        var project = projectResult.Value;
        var resolvedName = project.Name;

        // Read before the run is recorded: the project's policy inherits from the server's defaults, read from their provider, and a
        // read that fails must not leave a run behind that nothing will start (FDW-3580, FDW-4053).
        var rootPolicy = await policyResolver.ResolveForRootNode(project, cancellationToken).ConfigureAwait(false);
        if (rootPolicy.IsFailure || rootPolicy.Value is not { } policy)
        {
            return GenericResult<UnifiedTriggerResponse>.Failure(rootPolicy.NoValueReason());
        }

        // Why the same rule as a pipeline trigger: the caller's own tenant wins, and the body's is honoured
        // only for a caller whose token carries no tenant. The tracker refuses a run with neither.
        var createResult = await executionTracker.CreateItem(
            ExecutionItemTypes.Project,
            $"{resolvedName}_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
            TriggerTenant.For(context.Caller, request.TenantId),
            subjectId: null,
            dueAt: null,
            parentId: null,
            correlationId: Guid.NewGuid().ToString(),
            triggerSource: triggerSource,
            parameters: new Dictionary<string, object?>
            {
                [ProjectNameParameter] = resolvedName,
                ["ProjectId"] = project.Id.ToString()
            },
            cancellationToken).ConfigureAwait(false);

        // The tracker's refusal stays the cause, so the answer's status is its code's (FDW-7989): a caller's tenant mistake is a 400, as at the
        // pipeline trigger.
        if (!createResult.IsSuccess)
        {
            return GenericResult.Caused(createResult,
                EtlServerLog.ExecutionRecordCreateFailed(context.Logger,
                    new InvalidOperationException(EtlServerLog.GetError(createResult, context.Logger)),
                    resolvedName,
                    EtlServerLog.GetError(createResult, context.Logger))).ToNewResult<UnifiedTriggerResponse>();
        }

        var executionId = createResult.Value!.Id;

        // Why: if approval gate is set, hold in AwaitingApproval — do NOT enqueue. The run is moved to that state (FDW-1740), so a waiting run is
        // told from any other new run, and only a decision by someone who holds pipelines:approve starts it. A hold that cannot be recorded is a
        // failure: answering AwaitingApproval for a run that is not marked as waiting would leave it waiting for nobody.
        // The project's own setting wins; a project that states none inherits the server default (a null column means inherit).
        if (policy.RequireApprovalToRun)
        {
            var held = await executionTracker.TransitionState(
                executionId, ExecutionStateTypes.AwaitingApproval, "Held for approval", "ApprovalGate", cancellationToken).ConfigureAwait(false);
            if (held.IsFailure)
            {
                return GenericResult<UnifiedTriggerResponse>.Failure(
                    EtlServerLog.ApprovalHoldFailed(context.Logger, executionId, resolvedName, held.CurrentMessage));
            }

            EtlServerLog.ExecutionAwaitingApproval(context.Logger, executionId, resolvedName);
            return GenericResult<UnifiedTriggerResponse>.Success(new UnifiedTriggerResponse
            {
                ExecutionId = executionId,
                Status = "AwaitingApproval"
            });
        }

        return GenericResult<UnifiedTriggerResponse>.Success(
            await ProjectRunOffer.Offer(projectQueue, executionTracker, context.Logger, executionId, resolvedName, triggerSource, cancellationToken).ConfigureAwait(false));
    }
    /// <inheritdoc />
    /// <remarks>The run is queued as the trigger would have queued it: from the project name and trigger source its record holds.</remarks>
    public override async Task<IGenericResult> Release(IExecutionItem execution, ItemTriggerContext context, CancellationToken cancellationToken = default)
    {
        if (!execution.Parameters.TryGetValue(ProjectNameParameter, out var name) || name is not string { Length: > 0 } projectName)
        {
            return GenericResult.Failure(ExecutionLog.ProjectRunIncomplete(context.Logger, execution.Id, "project name"));
        }

        if (execution.TriggerSource is not { Length: > 0 } triggerSource)
        {
            return GenericResult.Failure(ExecutionLog.ProjectRunIncomplete(context.Logger, execution.Id, "trigger source"));
        }

        var enqueued = await context.Services.GetRequiredService<ProjectExecutionQueue>().Enqueue(
            new ProjectExecutionRequest { ExecutionId = execution.Id, ProjectName = projectName, TriggerSource = triggerSource }, cancellationToken).ConfigureAwait(false);
        return enqueued
            ? GenericResult.Success()
            : GenericResult.Failure(ExecutionLog.ProjectQueueFullOnRelease(context.Logger, execution.Id, projectName));
    }
}
