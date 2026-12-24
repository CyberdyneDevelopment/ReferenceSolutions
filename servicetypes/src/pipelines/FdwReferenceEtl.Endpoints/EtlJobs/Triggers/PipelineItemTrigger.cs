using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Operations.Execution;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Abstractions.Runs;
using Fdw.Services.Pipelines.Notifications;
using FdwReferenceEtl.Endpoints.Execution.Logging;
using FdwReferenceEtlJobs.Endpoints.Logging;
using Microsoft.Extensions.DependencyInjection;
using Fdw.Services.Hosts.Abstractions;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>Starts a pipeline (FDW-9533) through <see cref="PipelineTrigger"/>, built from the request's services as the webhook route builds it.</summary>
[TypeOption(typeof(ItemTriggers), "PipelineTrigger")]
[ExcludeFromCodeCoverage(Justification = "Covered by ItemTriggers.feature; the generator's members are not.")]
public sealed class PipelineItemTrigger : ItemTriggerBase
{
    /// <summary>Initializes a new instance of the <see cref="PipelineItemTrigger"/> class.</summary>
    public PipelineItemTrigger()
        : base("PipelineTrigger", ExecutionItemTypes.Pipeline.Name, ExecutionItemTypes.Job.Name)
    {
    }

    /// <inheritdoc />
    public override Task<IGenericResult<UnifiedTriggerResponse>> Trigger(UnifiedTriggerRequest request, ItemTriggerContext context, CancellationToken cancellationToken = default)
    {
        var services = context.Services;
        return new PipelineTrigger(
            services.GetRequiredService<IPipelineRunAcceptance>(),
            services.GetRequiredService<IEtlPipelineProvider>(),
            services.GetRequiredService<IPipelineConfigurationProvider>(),
            services.GetRequiredService<IAuthenticationContextAccessor>(),
            services.GetRequiredService<IPipelineRuns>(),
            services.GetRequiredService<IPipelineRunHolds>(),
            services.GetRequiredService<IPipelineStatusBroadcaster>(),
            services.GetRequiredService<PipelineRunAuthority>(),
            services.GetRequiredService<IScheduleRunAs>(),
            services.GetRequiredService<IManualTriggerTenants>(),
            services.GetRequiredService<IPipelineTenants>(),
            context.Logger).Trigger(request, context.Caller, null, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The request the trigger kept for the run is started as it was, through the pipeline layer with the execution the trigger opened (FDW-6131); if it is
    /// not taken it is kept again, so the decision can be made again.
    /// </remarks>
    public override async Task<IGenericResult> Release(IExecutionItem execution, ItemTriggerContext context, CancellationToken cancellationToken = default)
    {
        var holds = context.Services.GetRequiredService<IPipelineRunHolds>();
        var held = holds.Take(execution.Id);
        if (held is null)
        {
            return GenericResult.Failure(ExecutionLog.PipelineRunHoldLost(context.Logger, execution.Id));
        }

        if (held.TenantId is not { } tenantId)
        {
            _ = holds.Hold(held);
            return GenericResult.Failure(EtlServerLog.StartWithoutTenant(context.Logger, held.PipelineName, execution.Id));
        }

        var started = await context.Services.GetRequiredService<IPipelineRuns>().Start(PipelineStarts.Release(held, tenantId), cancellationToken).ConfigureAwait(false);
        if (started.IsSuccess)
        {
            return GenericResult.Success();
        }

        _ = holds.Hold(held);
        return QueuedPipelineRunner.IsQueueRefusal(started, out var refused)
            ? GenericResult.Failure(ExecutionLog.PipelineQueueFullOnRelease(context.Logger, execution.Id, held.PipelineName, refused.Reason))
            : started;
    }
}
