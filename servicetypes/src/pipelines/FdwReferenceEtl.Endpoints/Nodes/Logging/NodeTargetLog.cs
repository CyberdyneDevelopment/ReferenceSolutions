using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtl.Endpoints.Nodes.Logging;

/// <summary>
/// MessageLogging definitions for <see cref="OrchestrationNodeAuthorizationTargetKind"/> (FDW-9808, FDW-9798): how an orchestration node (a project,
/// stage or step) a request names as its authorization target is resolved to the tenant that holds it, and each reason it cannot be. A failure
/// here refuses the call (FDW's target check answers it as AUTHTARGET 101005, with this message as the reason).
/// </summary>
[ExcludeFromCodeCoverage]
[MessageLoggingTypeCode("NODES")]
public static partial class NodeTargetLog
{
    /// <summary>Logs that a node named as an authorization target is being resolved to its tenant.</summary>
    [MessageLogging(EventId = 9230, Level = LogLevel.Trace, Message = "Resolving orchestration node '{value}' to the tenant that holds it, as an authorization target")]
    public static partial IGenericMessage Resolving(ILogger logger, string value);

    /// <summary>Logs that a node named as an authorization target resolved to its tenant.</summary>
    [MessageLogging(EventId = 9231, Level = LogLevel.Debug, Message = "Orchestration node '{nodeId}' is held by tenant '{tenantId}'")]
    public static partial IGenericMessage Resolved(ILogger logger, Guid nodeId, Guid tenantId);

    /// <summary>Logs that the value a request names as its node is not a node id.</summary>
    [MessageLogging(EventId = 20001, Level = LogLevel.Warning,
        Message = "The orchestration node named as an authorization target, '{value}', is not a node id",
        ClientMessage = "The node is not a node id")]
    public static partial IGenericMessage NotAnId(ILogger logger, string value);

    /// <summary>Logs that no node has the id a request names as its target.</summary>
    [MessageLogging(EventId = 30004, Level = LogLevel.Warning,
        Message = "Orchestration node '{nodeId}', named as an authorization target, was not found, or is not visible to the caller",
        ClientMessage = "Node was not found")]
    public static partial IGenericMessage NotFound(ILogger logger, Guid nodeId);

    /// <summary>Logs that the host registered no orchestration node provider, so no node can be read to find its tenant.</summary>
    [MessageLogging(EventId = 90007, Level = LogLevel.Error,
        Message = "Orchestration node '{nodeId}' cannot be resolved to its tenant: the host registered no IOrchestrationNodeConfigurationProvider",
        ClientMessage = "The node could not be checked")]
    public static partial IGenericMessage ProviderMissing(ILogger logger, Guid nodeId);

    /// <summary>Logs that the read of a node named as a target failed.</summary>
    [MessageLogging(EventId = 90008, Level = LogLevel.Error,
        Message = "Orchestration node '{nodeId}' could not be read to resolve its tenant: {reason}",
        ClientMessage = "The node could not be checked")]
    public static partial IGenericMessage ReadFailed(ILogger logger, Guid nodeId, string reason);

    /// <summary>Logs that a node named as a target states no tenant, so nothing can be shown to reach it.</summary>
    [MessageLogging(EventId = 90009, Level = LogLevel.Error,
        Message = "Orchestration node '{nodeId}' states no tenant, so it cannot be resolved as an authorization target",
        ClientMessage = "The node could not be checked")]
    public static partial IGenericMessage NoTenant(ILogger logger, Guid nodeId);
}
