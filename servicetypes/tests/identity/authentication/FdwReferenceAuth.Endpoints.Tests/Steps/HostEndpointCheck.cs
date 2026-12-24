using FastEndpoints;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.Security;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>
/// A host's own endpoint check (FDW-9707), declared as an option of FDW's <see cref="EndpointCheckTypes"/> with an order after FDW's two, so RST
/// attaches it after them with no change to RST. Registered by <see cref="HostEndpointCheckRegistration"/>.
/// </summary>
[TypeOption(typeof(EndpointCheckTypes), "HostCheck")]
public sealed class HostEndpointCheck : EndpointCheckTypeBase
{
    /// <summary>Initializes a new instance of the <see cref="HostEndpointCheck"/> class.</summary>
    public HostEndpointCheck() : base("HostCheck", 300) { }

    /// <inheritdoc />
    public override IGlobalPreProcessor CreatePreProcessor() => new HostCheckPreProcessor();
}
