using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceAuth.Endpoints.UserEndpointOptions;

/// <summary>
/// Option for <see cref="ClearUserAudienceEndpoint"/>.
/// </summary>
[WebMcpTool("clear_user_audience", "Clear the tenant a user serves (its audience).")]
[TypeOption(typeof(UserEndpoints), "ClearUserAudience")]
public class ClearUserAudienceOption : UserEndpointBase<ClearUserAudienceEndpoint>
{
}
