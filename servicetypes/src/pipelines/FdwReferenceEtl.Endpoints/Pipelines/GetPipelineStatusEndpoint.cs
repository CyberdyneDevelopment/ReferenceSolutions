using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Runs;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Web.RestEndpoints.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferencePipelines.Endpoints.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Endpoint to get the status of a specific pipeline.
/// Sealed closure of generic base class from Fdw.Services.Pipelines.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetPipelineStatusEndpoint : GetPipelineStatusEndpointBase
{
    private readonly IEtlPipelineProvider _pipelineProvider;
    private readonly IPipelineConfigurationProvider _configurations;
    private readonly ILogger<GetPipelineStatusEndpoint> _logger;

    /// <inheritdoc />
    public GetPipelineStatusEndpoint(
        IEtlPipelineProvider pipelineProvider,
        IPipelineConfigurationProvider configurations,
        ILogger<GetPipelineStatusEndpoint> logger)
    {
        _pipelineProvider = pipelineProvider;
        _configurations = configurations;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The base answers from a response alone, so it has no way to say a read failed: its only failure is "not found". This route answers from results (FDW-8797): a pipeline that is
    /// not there is 404, as before; a read that FAILED answers its own failure through the route's mapper, never "not found" and never "Ready". The base takes a result in 1.8.1.
    /// </remarks>
    public override async Task HandleAsync(GetPipelineStatusRequest request, CancellationToken ct)
    {
        var status = await Status(request, ct).ConfigureAwait(false);
        if (status.IsFailure)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(status, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (status.Value is not { } response)
        {
            await HttpContext.WriteNotFound("PipelineStatus", request.Name, ct).ConfigureAwait(false);
            return;
        }

        await Send.OkAsync(response, ct).ConfigureAwait(false);
    }

    /// <summary>Not used: this route answers from results in <see cref="HandleAsync"/>, which the base's response-only member cannot carry.</summary>
    protected override Task<GetPipelineStatusResponse> RetrieveStatus(GetPipelineStatusRequest request, CancellationToken ct)
        => throw new InvalidOperationException($"{nameof(GetPipelineStatusEndpoint)} answers from {nameof(HandleAsync)}, not from {nameof(RetrieveStatus)}");

    // The status of a pipeline by name: null when it is not there, the failure of a read that failed, otherwise the pipeline as it is.
    private async Task<IGenericResult<GetPipelineStatusResponse?>> Status(GetPipelineStatusRequest request, CancellationToken ct)
    {
        PipelineLog.FetchingPipeline(_logger, request.Name);

        var pipelineResult = await _pipelineProvider.Get(request.Name, ct).ConfigureAwait(false);
        if (pipelineResult.IsFailure)
        {
            return FailureCategory.IsMissing(pipelineResult)
                ? GenericResult<GetPipelineStatusResponse?>.Success(null)
                : pipelineResult.ToNewResult<GetPipelineStatusResponse?>();
        }

        // Why the resolved pipeline's own type (FDW-899): the provider hands back the live pipeline,
        // which states what it is; this used to answer "Unknown" for every pipeline it found.
        using var pipeline = pipelineResult.Value!;

        // An abstract pipeline (FDW-8724) is found, and it is not ready: it states what it reads and writes and has no steps, so a start of it is refused. "Ready" would say it can be
        // started, so it is said only of a pipeline that was read: the check is the one every start asks, on the pipeline read whole (a read of the record alone holds no components),
        // and a read that fails is its own failure.
        var configured = await _configurations.Get(request.Name, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, ct).ConfigureAwait(false);
        if (configured.IsFailure)
        {
            return FailureCategory.IsMissing(configured)
                ? GenericResult<GetPipelineStatusResponse?>.Success(null)
                : configured.ToNewResult<GetPipelineStatusResponse?>();
        }

        if (configured.Value is not { } configuration)
            return GenericResult<GetPipelineStatusResponse?>.Success(null);

        return GenericResult<GetPipelineStatusResponse?>.Success(new GetPipelineStatusResponse
        {
            Found = true,
            Message = AbstractPipelineStart.Refusal(configuration, NullLogger.Instance) is null ? "Ready" : "Abstract",
            Pipeline = new PipelineStatusInfo
            {
                Name = request.Name,
                PipelineType = pipeline.PipelineType,
                IsExecuting = false
            }
        });
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Pipelines");
    }
}
