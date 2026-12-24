using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Replace a webhook trigger (proxy). Forwards the replacement to the ETL server.</summary>
[ExcludeFromCodeCoverage]
public sealed class UpdateWebhookProxyEndpoint : WebhookProxyEndpointBase
{
    /// <inheritdoc />
    public UpdateWebhookProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<UpdateWebhookProxyEndpoint> logger)
        : base(jobClients, logger)
    {
    }

    /// <inheritdoc />
    protected override string RequiredPolicy => "webhooks:write";

    /// <inheritdoc />
    protected override System.Net.Http.HttpMethod Method => System.Net.Http.HttpMethod.Patch;

    /// <inheritdoc />
    protected override string TargetPath() => $"webhooks/{Route<string>("Name")}";

    /// <inheritdoc />
    public override void Configure()
    {
        Patch("/webhooks/{Name}");
        ConfigureWebhooks("Replace a webhook trigger (proxy)", "Forwards the replacement to the ETL server.");
    }
}
