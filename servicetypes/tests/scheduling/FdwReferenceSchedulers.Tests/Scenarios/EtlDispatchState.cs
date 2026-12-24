using Fdw.Services.Abstractions;
using Fdw.Results;
using Fdw.Services.Pipelines.Clients.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.EtlDispatch;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>
/// What one scenario of EtlDispatchPipelineId.feature (FDW-1088) holds between its steps: the dispatcher over a schedule provider and an ETL client, each trigger it
/// sent, and the answer to the last fire.
/// </summary>
internal sealed class EtlDispatchState
{
    /// <summary>The pipeline the job holds.</summary>
    public static readonly Guid PipelineId = new("33333333-3333-3333-3333-333333333333");

    /// <summary>The schedule's tenant.</summary>
    public static readonly Guid TenantId = new("11111111-1111-1111-1111-111111111111");

    /// <summary>The schedule's id.</summary>
    public static readonly Guid ScheduleId = new("44444444-4444-4444-4444-444444444444");

    /// <summary>Initializes a new instance of the <see cref="EtlDispatchState"/> class, keeping every trigger the client is sent.</summary>
    public EtlDispatchState()
    {
        Client
            .Setup(c => c.Trigger(It.IsAny<TriggerPipelineRequest>(), It.IsAny<CancellationToken>()))
            .Callback((TriggerPipelineRequest request, CancellationToken _) => Sent.Add(request))
            .ReturnsAsync(GenericResult<TriggerPipelineResponse>.Success(new TriggerPipelineResponse { ExecutionId = Guid.NewGuid() }));
        Target
            .Setup(t => t.Get(It.IsAny<IScheduleImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IPipelineJobClient>.Success(Client.Object));
    }

    /// <summary>Gets what gives the client of the firing schedule's connection.</summary>
    public Mock<IScheduleDispatchTarget> Target { get; } = new();

    /// <summary>Gets the ETL server's client.</summary>
    public Mock<IPipelineJobClient> Client { get; } = new();

    /// <summary>Gets the schedule provider.</summary>
    public Mock<IScheduleConfigurationProvider> Schedules { get; } = new();

    /// <summary>Gets each trigger the dispatcher sent, in order.</summary>
    public List<TriggerPipelineRequest> Sent { get; } = [];

    /// <summary>Gets or sets the answer to the last fire, or none before a fire.</summary>
    public IGenericResult? Answer { get; set; }

    /// <summary>The dispatcher, as the host builds it.</summary>
    public EtlDispatchExecutionHandler Dispatcher() => new(Target.Object, Schedules.Object, NullLogger<EtlDispatchExecutionHandler>.Instance);

    /// <summary>The schedule "NightlyAt2" of the pipeline "Nightly" in the schedule's tenant, storing the pipeline given, as the provider answers it.</summary>
    public ScheduleImplementationConfiguration Stores(Guid pipelineId)
    {
        var schedule = new ScheduleImplementationConfiguration { Id = ScheduleId, Name = "NightlyAt2", PipelineId = pipelineId, PipelineName = "Nightly", TenantId = TenantId };
        Schedules
            .Setup(s => s.Get("NightlyAt2", ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Success(schedule));
        return schedule;
    }
}
