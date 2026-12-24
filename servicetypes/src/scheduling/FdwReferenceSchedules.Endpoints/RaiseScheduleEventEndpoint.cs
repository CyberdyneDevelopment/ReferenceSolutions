using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using Fdw.Services.Scheduling.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSchedules.Endpoints;

/// <summary>
/// Endpoint to raise a schedule event (FDW-8220): <c>POST /schedules/events/{EventName}</c>. Every enabled Event schedule waiting for it fires now.
/// Sealed closure of the generic base class from Fdw.Services.Scheduling.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class RaiseScheduleEventEndpoint : RaiseScheduleEventEndpointBase<IScheduleImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="RaiseScheduleEventEndpoint"/> class.</summary>
    /// <param name="provider">The schedule configuration provider.</param>
    /// <param name="schedulers">The provider of this host's scheduling engine.</param>
    /// <param name="logger">The logger.</param>
    public RaiseScheduleEventEndpoint(ScheduleConfigurationProvider provider, ISchedulerServiceProvider schedulers, ILogger<RaiseScheduleEventEndpoint> logger)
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
