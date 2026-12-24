using System.Linq;
using System.Net;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceHosts.SqlServerEndpoint.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.SqlServerEndpoint.PortSources;

/// <summary>
/// Where the SQL Server endpoint's TCP port comes from (FDW-5848). A host row names one in <c>PortSource</c>; there is
/// no default source, and a row that names none is refused.
/// </summary>
/// <remarks>
/// <para>
/// <c>OwnPort</c> is the row's own <c>Port</c>. <c>SlotFile</c> is <c>ports.tds</c> of the file <c>APP_SLOT_FILE</c>
/// names, so each copy of an app that runs twice on A/B slots binds its own port though both copies read one row.
/// The same shape as the OIDC callback address sources (FDW-5730): one option per source, chosen by name on the row.
/// </para>
/// <para>The source generator emits <c>ByName</c>, <c>All</c> and <c>NotFound</c>.</para>
/// </remarks>
[TypeCollection(typeof(SqlServerEndpointPortSourceBase), typeof(SqlServerEndpointPortSourceBase), typeof(SqlServerEndpointPortSources))]
public abstract partial class SqlServerEndpointPortSources : TypeCollectionBase<SqlServerEndpointPortSourceBase, SqlServerEndpointPortSourceBase>
{
    /// <summary>Lists the names a host row may state, for messages that say what was expected.</summary>
    /// <returns>The names, comma separated.</returns>
    public static string KnownNames() => string.Join(", ", All().Select(static option => option.Name));

    /// <summary>Reads what a host row states about its port: the source it names, applied by that source.</summary>
    /// <param name="endpoint">The row's name, for the messages.</param>
    /// <param name="source">The row's PortSource, as stated.</param>
    /// <param name="port">The row's Port, as stated; 0 is "not stated" (never a TCP port, so never a real value).</param>
    /// <param name="address">The address the row listens on, already checked.</param>
    /// <param name="slotFilePath">The path <c>APP_SLOT_FILE</c> names, or <see langword="null"/> when the host declares none.</param>
    /// <param name="logger">The logger refusals are written to.</param>
    /// <returns>The address and port to listen on; or the refusal naming what is missing or wrong.</returns>
    public static IGenericResult<IPEndPoint> Read(
        string endpoint, string? source, int port, IPAddress address, string? slotFilePath, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(source))
            return GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.PortSourceNotStated(logger, endpoint, KnownNames()));

        var chosen = ByName(source.Trim());
        return chosen.IsEmpty
            ? GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.PortSourceUnknown(logger, endpoint, source, KnownNames()))
            : chosen.Read(endpoint, port, address, slotFilePath, logger);
    }
}
