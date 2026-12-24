using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using Fdw.Services.Scheduling.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSchedules.Endpoints;

/// <summary>
/// Endpoint to fire an enabled schedule now, whatever its kind (FDW-8219): <c>POST /schedules/{Name}/fire</c>.
/// Sealed closure of the generic base class from Fdw.Services.Scheduling.Endpoints; the base hands the fire to this host's one scheduling engine.
/// </summary>
[ExcludeFromCodeCoverage]
public class FireScheduleEndpoint : FireScheduleEndpointBase<IScheduleImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="FireScheduleEndpoint"/> class.</summary>
    /// <param name="provider">The schedule configuration provider.</param>
    /// <param name="schedulers">The provider of this host's scheduling engine.</param>
    /// <param name="logger">The logger.</param>
    public FireScheduleEndpoint(ScheduleConfigurationProvider provider, ISchedulerServiceProvider schedulers, ILogger<FireScheduleEndpoint> logger)
        : base(logger, provider, schedulers)
    {
    }

    /// <inheritdoc />
    public override void Configure()
    {
        base.Configure();
        Tags("Schedules");
    }
}
