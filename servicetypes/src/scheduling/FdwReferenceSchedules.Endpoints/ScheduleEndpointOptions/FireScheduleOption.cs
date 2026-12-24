using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceSchedules.Endpoints.ScheduleEndpointOptions;

/// <summary>The FireSchedule endpoint (FDW-8219).</summary>
[WebMcpTool("fire_schedule", "Fire a schedule now.")]
[TypeOption(typeof(ScheduleEndpoints), "FireSchedule")]
public class FireScheduleOption : ScheduleEndpointBase<FireScheduleEndpoint>
{
}
