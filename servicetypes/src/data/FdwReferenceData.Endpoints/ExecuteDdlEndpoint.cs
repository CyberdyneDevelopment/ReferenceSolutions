using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Schema.Endpoints.Ddl;
using Fdw.Services.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceDdl.Endpoints;

/// <summary>
/// Endpoint to create a table on a connection.
/// Route: POST /connections/{Name}/execute-ddl
/// </summary>
/// <remarks>
/// Why this holds no SQL and no engine name (FDW-3617): the request is mapped to the one DDL model (<see cref="ExecuteDdlCommands"/>) and run
/// through <see cref="ISchemaDdlService"/>, which finds the connection's type. The type writes the commands in its own dialect, checks the
/// column types against its own, and runs them; a type that offers no DDL execution is refused with a coded message.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ExecuteDdlEndpoint : ExecuteDdlEndpointBase
{
    private readonly ISchemaDdlService _ddl;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteDdlEndpoint"/> class.
    /// </summary>
    public ExecuteDdlEndpoint(ISchemaDdlService ddl, ILogger<ExecuteDdlEndpoint>? logger = null)
        : base(logger ?? NullLogger<ExecuteDdlEndpoint>.Instance)
    {
        _ddl = ddl;
    }

    /// <inheritdoc/>
    protected override string PolicyName => "datastores:write";

    /// <inheritdoc/>
    protected override void OnBeforeConfiguring()
    {
        Tags("Schema");
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult> ExecuteDdl(ExecuteDdlRequest request, CancellationToken ct)
        => _ddl.Execute(request.Name, [ExecuteDdlCommands.CreateTable(request)], ct);
}
