using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// What the webhook trigger forwarding endpoints share (FDW-1884, as the stored script ones do): they take no typed request, forward as they were called, and
/// answer 502 when the ETL server cannot be reached. The policy is the ETL server's own, so a caller without it is refused there.
/// </summary>
public abstract class WebhookProxyEndpointBase : EndpointWithoutRequest
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="WebhookProxyEndpointBase"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    protected WebhookProxyEndpointBase(IPipelineJobClientProvider jobClients, ILogger logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <summary>Gets the policy the caller must hold; the ETL server checks it again.</summary>
    protected abstract string RequiredPolicy { get; }

    /// <summary>Gets the HTTP method forwarded.</summary>
    protected abstract System.Net.Http.HttpMethod Method { get; }

    /// <summary>Gets the ETL server's path for this request, without a leading slash.</summary>
    protected abstract string TargetPath();

    /// <summary>Sets the route, the verb and the summary.</summary>
    /// <param name="summary">The one-line summary.</param>
    /// <param name="description">What the endpoint forwards.</param>
    protected void ConfigureWebhooks(string summary, string description)
    {
        Policies(RequiredPolicy);
        Summary(s =>
        {
            s.Summary = summary;
            s.Description = description;
        });
        Tags("Webhooks");
    }

    /// <inheritdoc />
    public override async Task HandleAsync(CancellationToken ct)
    {
        var relayed = await EtlForwarder.Forward(HttpContext, _jobClients, _logger, Method, TargetPath(), FdwReferenceProxyAnswerLog.WebhookProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
