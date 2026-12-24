using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Create a stored script (proxy). Forwards the stored script to the ETL server, which owns scripts.</summary>
[ExcludeFromCodeCoverage]
public sealed class CreateScriptProxyEndpoint : ScriptProxyEndpointBase
{
    /// <inheritdoc />
    public CreateScriptProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<CreateScriptProxyEndpoint> logger)
        : base(jobClients, logger)
    {
    }

    /// <inheritdoc />
    protected override string RequiredPolicy => "scripts:write";

    /// <inheritdoc />
    protected override System.Net.Http.HttpMethod Method => System.Net.Http.HttpMethod.Post;

    /// <inheritdoc />
    protected override string TargetPath() => "scripts";

    /// <inheritdoc />
    public override void Configure()
    {
        Post("/scripts");
        ConfigureScripts("Create a stored script (proxy)", "Forwards the stored script to the ETL server, which owns scripts.");
    }
}
