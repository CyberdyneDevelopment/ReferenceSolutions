using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Replace a stored script (proxy). Forwards the replacement to the ETL server.</summary>
[ExcludeFromCodeCoverage]
public sealed class UpdateScriptProxyEndpoint : ScriptProxyEndpointBase
{
    /// <inheritdoc />
    public UpdateScriptProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<UpdateScriptProxyEndpoint> logger)
        : base(jobClients, logger)
    {
    }

    /// <inheritdoc />
    protected override string RequiredPolicy => "scripts:write";

    /// <inheritdoc />
    protected override System.Net.Http.HttpMethod Method => System.Net.Http.HttpMethod.Patch;

    /// <inheritdoc />
    protected override string TargetPath() => $"scripts/{Route<string>("Name")}";

    /// <inheritdoc />
    public override void Configure()
    {
        Patch("/scripts/{Name}");
        ConfigureScripts("Replace a stored script (proxy)", "Forwards the replacement to the ETL server.");
    }
}
