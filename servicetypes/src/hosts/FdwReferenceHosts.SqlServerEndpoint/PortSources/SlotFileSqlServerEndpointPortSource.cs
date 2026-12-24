using System.Globalization;
using System.Net;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Data.Configuration;
using FdwReferenceHosts.SqlServerEndpoint.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.SqlServerEndpoint.PortSources;

/// <summary>
/// The port is <c>ports.tds</c> of the slot file <c>APP_SLOT_FILE</c> names (FDW-5848), read with the framework's
/// <see cref="SlotFile"/>, so each copy of an app on A/B slots binds its own port from one shared row.
/// </summary>
/// <remarks>
/// The row must not also state a <c>Port</c>: a value that this source never reads would be a second source. A host
/// with no <c>APP_SLOT_FILE</c>, a file that cannot be read, and a file with no usable <c>ports.tds</c> are each refused
/// with their own coded message; no port is ever assumed.
/// </remarks>
[TypeOption(typeof(SqlServerEndpointPortSources), "SlotFile")]
public sealed class SlotFileSqlServerEndpointPortSource : SqlServerEndpointPortSourceBase
{
    /// <summary>The name the slot file gives the endpoint's port: <c>ports.tds</c>, flattened.</summary>
    public const string PortKey = "ports" + SlotFile.PathSeparator + "tds";

    /// <summary>Initializes a new instance of the <see cref="SlotFileSqlServerEndpointPortSource"/> class.</summary>
    public SlotFileSqlServerEndpointPortSource()
        : base("SlotFile", "Slot file", "The TCP port the slot file states as ports.tds; the row states no Port")
    {
    }

    /// <inheritdoc/>
    protected override IGenericResult<IPEndPoint> ReadPort(string endpoint, int port, IPAddress address, string? slotFilePath, ILogger logger)
    {
        if (port != 0)
            return GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.PortAlsoStated(logger, endpoint, port));

        if (slotFilePath is null)
            return GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.SlotFileNotDeclared(logger, endpoint, SlotFile.EnvironmentVariableName));

        var file = SlotFile.Read(slotFilePath, logger);
        if (file.IsFailure || file.Value is not { } slot)
            return file.ToNewResult<IPEndPoint>();

        if (!slot.Values.TryGetValue(PortKey, out var stated))
            return GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.SlotFilePortNotStated(logger, endpoint, slotFilePath, PortKey));

        return int.TryParse(stated, NumberStyles.None, CultureInfo.InvariantCulture, out var tds) && tds is >= 1 and <= IPEndPoint.MaxPort
            ? GenericResult<IPEndPoint>.Success(new IPEndPoint(address, tds))
            : GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.SlotFilePortInvalid(logger, endpoint, slotFilePath, PortKey, stated));
    }
}
