using System.Net;
using Fdw.Collections;
using Fdw.Results;
using FdwReferenceHosts.SqlServerEndpoint.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.SqlServerEndpoint.PortSources;

/// <summary>
/// A source of the SQL Server endpoint's TCP port (FDW-5848): it checks what the host row states beside it and gives
/// the address and port to listen on.
/// </summary>
public abstract class SqlServerEndpointPortSourceBase : TypeOptionBase<SqlServerEndpointPortSourceBase>
{
    /// <summary>Initializes the Empty/NotFound sentinel (source-generated).</summary>
    protected SqlServerEndpointPortSourceBase()
        : base(string.Empty)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SqlServerEndpointPortSourceBase"/> class.</summary>
    /// <param name="name">The source's name, as a host row's PortSource states it.</param>
    /// <param name="displayName">The name shown to a person.</param>
    /// <param name="description">Where the port comes from.</param>
    protected SqlServerEndpointPortSourceBase(string name, string displayName, string description)
        : base(name, $"SqlServerEndpointPort:{name}", displayName, description, "SqlServerEndpointPort")
    {
    }

    /// <summary>Gets whether this is the Empty/NotFound sentinel, returned for a name no option answers to.</summary>
    public bool IsEmpty => string.IsNullOrEmpty(Name);

    /// <summary>Checks the row's Port against this source and gives the address and port to listen on.</summary>
    /// <param name="endpoint">The row's name, for the messages.</param>
    /// <param name="port">The row's Port, as stated; 0 is "not stated".</param>
    /// <param name="address">The address the row listens on, already checked.</param>
    /// <param name="slotFilePath">The path <c>APP_SLOT_FILE</c> names, or <see langword="null"/> when the host declares none.</param>
    /// <param name="logger">The logger refusals are written to.</param>
    /// <returns>The address and port to listen on, or the refusal.</returns>
    public IGenericResult<IPEndPoint> Read(string endpoint, int port, IPAddress address, string? slotFilePath, ILogger logger)
        => ReadPort(endpoint, port, address, slotFilePath, logger);

    /// <summary>The source's own step.</summary>
    /// <param name="endpoint">The row's name, for the messages.</param>
    /// <param name="port">The row's Port, as stated.</param>
    /// <param name="address">The address the row listens on.</param>
    /// <param name="slotFilePath">The path <c>APP_SLOT_FILE</c> names, or <see langword="null"/>.</param>
    /// <param name="logger">The logger refusals are written to.</param>
    /// <returns>The address and port to listen on, or the refusal.</returns>
    /// <remarks>
    /// Virtual and refusing rather than abstract: the generated NotFound sentinel overrides abstract members as
    /// public, and this one is protected. Every source overrides it; the sentinel is refused as a source no option
    /// answers to.
    /// </remarks>
    protected virtual IGenericResult<IPEndPoint> ReadPort(string endpoint, int port, IPAddress address, string? slotFilePath, ILogger logger)
        => GenericResult<IPEndPoint>.Failure(SqlServerEndpointHostLog.PortSourceUnknown(logger, endpoint, Name, SqlServerEndpointPortSources.KnownNames()));
}
