using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Proxy endpoint to list the pipelines that are templates from the ETL server (FDW-3379).
/// GET /api/v1/pipelines/templates → EtlServer GET /api/v1/pipelines/templates
/// </summary>
/// <remarks>
/// The query string is forwarded as the caller sent it (FDW-8831), as the pipeline list's proxy does (<see cref="GetPipelinesProxyEndpoint"/>, FDW-4101): this proxy read the templates through
/// IPipelineClient.ListTemplates, which called the ETL host with no parameter, so <c>tag</c>, <c>q</c>, <c>skip</c> and <c>take</c> never reached it and every request got the same list.
/// The ETL host owns the templates and the paging settings, so it judges the query in one place and answers its page (items, skip, take, hasMore) or its refusal, which
/// <see cref="UpstreamPassThrough"/> hands back with its status and code.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListPipelineTemplatesProxyEndpoint : EndpointWithoutRequest
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<ListPipelineTemplatesProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="ListPipelineTemplatesProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger for this endpoint.</param>
    public ListPipelineTemplatesProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListPipelineTemplatesProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/pipelines/templates");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "List pipeline templates (proxy)";
            s.Description = "Forwards the request (q, tag, skip, take, total) to the ETL server, which owns pipelines, and relays its page of the pipelines that are templates: skip, take, hasMore and items.";
        });
        Tags("Pipelines");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(CancellationToken ct)
    {
        // A coded failure, not an empty list: a proxy that cannot reach its upstream has not learned that there
        // are no templates. The console renders those two differently and cannot tell them apart
        // from a 200 with nothing in it.
        var relayed = await EtlGetForwarder.Forward(HttpContext, _jobClients, _logger, "pipelines/templates", FdwReferenceProxyAnswerLog.ListPipelineTemplatesProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
