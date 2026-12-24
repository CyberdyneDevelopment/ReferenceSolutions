using System.Diagnostics.CodeAnalysis;
using System;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceProjects.Endpoints.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Results;

namespace FdwReferenceProjects.Endpoints;

/// <summary>
/// Request for getting a project by ID.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class GetProjectRequest
{
    /// <summary>Gets or sets the project identifier: the target a caller's tenant details must reach, through the tenant that holds the project (FDW-9798).</summary>
    [AuthorizationTarget("tenant", Kind = "orchestration_node")]
    public Guid Id { get; set; }
}

/// <summary>
/// Gets a project by ID with full Stages → Steps tree, mapped to ProjectConfiguration.
/// Uses depth=int.MaxValue to inflate the complete hierarchy.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class GetProjectEndpoint : Endpoint<GetProjectRequest, ProjectConfiguration>
{
    private readonly IOrchestrationNodeConfigurationProvider _provider;
    private readonly ILogger<GetProjectEndpoint> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetProjectEndpoint"/> class.
    /// </summary>
    public GetProjectEndpoint(
        IOrchestrationNodeConfigurationProvider provider,
        ILogger<GetProjectEndpoint> logger)
    {
        _provider = provider;
        _logger = logger ?? NullLogger<GetProjectEndpoint>.Instance;
    }

    /// <inheritdoc />
    public override void Configure()
    {
        Get("/projects/{id}");
#if DEVELOP
        AllowAnonymous();
#else
        Policies("projects:read");
#endif
        Summary(s =>
        {
            s.Summary = "Get an ETL project by ID";
            s.Description = "Returns the full project tree (Stages → Steps → Pipelines) mapped to ProjectConfiguration.";
        });
        Tags("Projects");
    }

    /// <inheritdoc />
    public override async Task HandleAsync(GetProjectRequest req, CancellationToken ct)
    {
        ProjectLog.GettingProject(_logger, req.Id);

        // Why: int.MaxValue inflates the complete Stage→Step tree so the response matches
        // ProjectConfiguration.Stages[].Steps[] as the client contract expects.
        var result = await _provider.Get(req.Id, ct).ConfigureAwait(false);
        if (result.IsFailure)
        {
            ProjectLog.ProjectGetFailed(_logger, req.Id, result.CurrentMessage);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(result, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (result.Value is null)
        {
            ProjectLog.ProjectNotFound(_logger, req.Id);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(ProjectLog.GetProjectProjectNotFound(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        var mapped = OrchestrationNodeMapper.ToProject(result.Value, _logger);
        if (mapped is null)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(ProjectLog.GetProjectProjectNotMappable(_logger, req.Id)), HttpContext)).ConfigureAwait(false);
            return;
        }

        ProjectLog.ProjectRetrieved(_logger, req.Id);
        await Send.OkAsync(mapped, ct).ConfigureAwait(false);
    }
}
