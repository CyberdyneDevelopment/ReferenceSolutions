using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceAuth.Endpoints.UserEndpointOptions;

/// <summary>
/// Option for <see cref="SetUserAudienceEndpoint"/>.
/// </summary>
[WebMcpTool("set_user_audience", "Set the tenant a user serves (its audience).")]
[TypeOption(typeof(UserEndpoints), "SetUserAudience")]
public class SetUserAudienceOption : UserEndpointBase<SetUserAudienceEndpoint>
{
}
