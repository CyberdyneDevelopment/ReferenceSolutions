using System.Net;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceHosts.SqlServerEndpoint.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.SqlServerEndpoint.PortSources;

/// <summary>
/// The port is the row's own <c>Port</c> (FDW-5848): how every endpoint row worked before the source was named.
/// </summary>
/// <remarks>
/// A host that runs in more than one copy at once (A/B slots) must not use it: every copy binds the one port the row
/// states. <see cref="SlotFileSqlServerEndpointPortSource"/> is the source for those.
/// </remarks>
[TypeOption(typeof(SqlServerEndpointPortSources), "OwnPort")]
public sealed class OwnPortSqlServerEndpointPortSource : SqlServerEndpointPortSourceBase
{
    /// <summary>Initializes a new instance of the <see cref="OwnPortSqlServerEndpointPortSource"/> class.</summary>
    public OwnPortSqlServerEndpointPortSource()
        : base("OwnPort", "Own port", "The TCP port the host row states in Port, the same for every copy of the host")
    {
    }

    /// <inheritdoc/>
    protected override IGenericResult<IPEndPoint> ReadPort(string endpoint, int port, IPAddress address, string? slotFilePath, ILogger logger)
        => port is >= 1 and <= IPEndPoint.MaxPort
            ? GenericResult<IPEndPoint>.Success(new IPEndPoint(address, port))
            : GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.OwnPortInvalid(logger, endpoint, port));
}
