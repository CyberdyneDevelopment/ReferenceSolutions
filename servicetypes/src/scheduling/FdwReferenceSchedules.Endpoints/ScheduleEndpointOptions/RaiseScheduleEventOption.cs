using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceSchedules.Endpoints.ScheduleEndpointOptions;

/// <summary>The RaiseScheduleEvent endpoint (FDW-8220).</summary>
[WebMcpTool("raise_schedule_event", "Raise an event that fires the schedules waiting for it.")]
[TypeOption(typeof(ScheduleEndpoints), "RaiseScheduleEvent")]
public class RaiseScheduleEventOption : ScheduleEndpointBase<RaiseScheduleEventEndpoint>
{
}
