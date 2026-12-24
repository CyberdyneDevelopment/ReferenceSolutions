using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Claims.Abstractions;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Etl.Projects.Abstractions;
using FdwReferenceEtl.Endpoints.Nodes.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Nodes;

/// <summary>
/// The kind of authorization target that is an ETL orchestration node (FDW-9808, first written for projects in FDW-9798, FDW-9711): a request
/// that names a node by its id, as <c>[AuthorizationTarget("tenant", Kind = "orchestration_node")]</c> declares it, is matched against the token's
/// tenant details by the tenant that holds the node, never by the node id itself.
/// </summary>
/// <remarks>
/// A project, a stage and a step are all orchestration nodes: rows of one node table, each stating its own tenant, read by one provider. So one
/// kind serves the project routes and the node routes; a second kind with the same read would be two names for one thing.
/// The node is read through the domain's own <see cref="IOrchestrationNodeConfigurationProvider"/> from the request's services, so the read goes
/// through the configuration gateway like every other read of a node. A value that is not an id, a host with no provider, a read that fails, a
/// node that is not found and a node that states no tenant each fail with their own message, and FDW's target check then refuses the call:
/// nothing that cannot be placed in a tenant is ever shown reached.
/// The kind is declared here, in a library the ETL host references, because the registration generator collects the options of the assemblies a
/// host references and never those of the host's own executable.
/// </remarks>
[TypeOption(typeof(AuthorizationTargetKinds), "orchestration_node")]
public sealed class OrchestrationNodeAuthorizationTargetKind : AuthorizationTargetKindBase
{
    /// <summary>Initializes a new instance of the <see cref="OrchestrationNodeAuthorizationTargetKind"/> class.</summary>
    public OrchestrationNodeAuthorizationTargetKind() : base("orchestration_node") { }

    /// <inheritdoc />
    /// <returns>The id of the tenant that holds the node, or a failure that says why the node cannot be placed in one.</returns>
    public override async Task<IGenericResult<IReadOnlyList<string>>> Resolve(string value, IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var logger = services.GetService<ILogger<OrchestrationNodeAuthorizationTargetKind>>() ?? NullLogger<OrchestrationNodeAuthorizationTargetKind>.Instance;
        NodeTargetLog.Resolving(logger, value);

        if (!Guid.TryParse(value, out var nodeId))
        {
            return GenericResult<IReadOnlyList<string>>.Failure(NodeTargetLog.NotAnId(logger, value));
        }

        if (services.GetService<IOrchestrationNodeConfigurationProvider>() is not { } nodes)
        {
            return GenericResult<IReadOnlyList<string>>.Failure(NodeTargetLog.ProviderMissing(logger, nodeId));
        }

        var read = await nodes.Get(nodeId, cancellationToken).ConfigureAwait(false);
        // Why Caused: a failed read carries its own code and messages, which pass up under this kind's message (FDW-8538).
        if (read.IsFailure)
        {
            return GenericResult.Caused(read, FailureCategory.IsMissing(read)
                    ? NodeTargetLog.NotFound(logger, nodeId)
                    : NodeTargetLog.ReadFailed(logger, nodeId, read.CurrentMessage ?? string.Empty))
                .ToNewResult<IReadOnlyList<string>>();
        }

        if (read.Value is not { } node)
        {
            return GenericResult<IReadOnlyList<string>>.Failure(NodeTargetLog.NotFound(logger, nodeId));
        }

        if (node.TenantId is not { } tenantId)
        {
            return GenericResult<IReadOnlyList<string>>.Failure(NodeTargetLog.NoTenant(logger, nodeId));
        }

        NodeTargetLog.Resolved(logger, nodeId, tenantId);
        return GenericResult<IReadOnlyList<string>>.Success([tenantId.ToString("D", CultureInfo.InvariantCulture)]);
    }
}
