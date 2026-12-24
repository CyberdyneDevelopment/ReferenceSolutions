using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Run a stored script (proxy). Forwards the run to the ETL server, which holds the script extension and the DataEngineer role check.</summary>
[ExcludeFromCodeCoverage]
public sealed class RunScriptProxyEndpoint : ScriptProxyEndpointBase
{
    /// <inheritdoc />
    public RunScriptProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<RunScriptProxyEndpoint> logger)
        : base(jobClients, logger)
    {
    }

    /// <inheritdoc />
    protected override string RequiredPolicy => "scripts:execute";

    /// <inheritdoc />
    protected override System.Net.Http.HttpMethod Method => System.Net.Http.HttpMethod.Post;

    /// <inheritdoc />
    protected override string TargetPath() => $"scripts/{Route<string>("Name")}/run";

    /// <inheritdoc />
    public override void Configure()
    {
        Post("/scripts/{Name}/run");
        ConfigureScripts("Run a stored script (proxy)", "Forwards the run to the ETL server, which holds the script extension and the DataEngineer role check.");
    }
}
