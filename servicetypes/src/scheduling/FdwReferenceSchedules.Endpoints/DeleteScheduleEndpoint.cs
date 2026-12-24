using Fdw.Services.Etl.Abstractions.Execution;
using Microsoft.Extensions.Logging;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Scheduling;
using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Scheduling.Abstractions.Configuration;
using Fdw.Services.Scheduling.Endpoints;
using FdwReferenceSchedules.Endpoints.Logging;

namespace FdwReferenceSchedules.Endpoints;

/// <summary>
/// Endpoint to delete a schedule.
/// Sealed closure of generic base class from Fdw.Services.Scheduling.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class DeleteScheduleEndpoint : DeleteScheduleEndpointBase<IScheduleImplementationConfiguration>
{
    /// <inheritdoc />
    public DeleteScheduleEndpoint(ScheduleConfigurationProvider provider, IConfigurationGatewayProvider gateways, IRunGrants runGrants, ILogger<DeleteScheduleEndpoint> logger)
        : base(logger, provider, gateways, runGrants) {
    }

    /// <inheritdoc />
    protected override void OnBeforeDelete(string identifier)
    {
        ScheduleLog.DeletingSchedule(Logger, identifier);
    }

    /// <inheritdoc />
    protected override void OnNotFound(string identifier)
    {
        ScheduleLog.ScheduleNotFound(Logger, identifier);
    }

    /// <inheritdoc />
    protected override void OnAfterDelete(string identifier)
    {
        ScheduleLog.ScheduleDeleted(Logger, identifier);
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Schedules");
    }
}
