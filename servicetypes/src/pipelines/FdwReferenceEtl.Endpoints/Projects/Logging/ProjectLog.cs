using System.Diagnostics.CodeAnalysis;
using System;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceProjects.Endpoints.Logging;

/// <summary>
/// MessageLogging definitions for ETL Project orchestration node endpoints.
/// EventId range: 9200-9229
/// </summary>
[ExcludeFromCodeCoverage]
[MessageLoggingTypeCode("FDW")]
public static partial class ProjectLog
{
    // ═══════════════════════════════════════════════════════════════════════════
    // List operations (9200-9204)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9200, Level = LogLevel.Trace, Message = "Listing projects")]
    public static partial IGenericMessage ListingProjects(ILogger logger);

    [MessageLogging(EventId = 9201, Level = LogLevel.Information, Message = "Listed {count} projects")]
    public static partial IGenericMessage ProjectsListed(ILogger logger, int count);

    [MessageLogging(EventId = 9202, Level = LogLevel.Error, Message = "Failed to list projects: {message}")]
    public static partial IGenericMessage ProjectsListFailed(ILogger logger, string? message);

    [MessageLogging(EventId = 9203, Level = LogLevel.Error, Message = "Project tree mapping failed — node '{nodeId}' has child with unrecognized NodeTypeId {nodeTypeId} (childId='{childId}')")]
    public static partial IGenericMessage ProjectUnknownChildNodeType(ILogger logger, Guid nodeId, int nodeTypeId, Guid childId);

    // ═══════════════════════════════════════════════════════════════════════════
    // Get operations (9205-9209)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9205, Level = LogLevel.Trace, Message = "Getting project '{projectId}'")]
    public static partial IGenericMessage GettingProject(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9206, Level = LogLevel.Information, Message = "Project '{projectId}' retrieved")]
    public static partial IGenericMessage ProjectRetrieved(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9207, Level = LogLevel.Warning, Message = "Project '{projectId}' not found")]
    public static partial IGenericMessage ProjectNotFound(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9208, Level = LogLevel.Error, Message = "Failed to get project '{projectId}': {message}")]
    public static partial IGenericMessage ProjectGetFailed(ILogger logger, Guid projectId, string? message);

    // ═══════════════════════════════════════════════════════════════════════════
    // Create operations (9210-9214)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9210, Level = LogLevel.Debug, Message = "Creating project '{name}'")]
    public static partial IGenericMessage CreatingProject(ILogger logger, string name);

    [MessageLogging(EventId = 9211, Level = LogLevel.Information, Message = "Project '{name}' created with ID '{projectId}'")]
    public static partial IGenericMessage ProjectCreated(ILogger logger, string name, Guid projectId);

    [MessageLogging(EventId = 9212, Level = LogLevel.Error, Message = "Failed to create project '{name}': {message}")]
    public static partial IGenericMessage ProjectCreateFailed(ILogger logger, string name, string? message);

    /// <summary>A project is created without saying whether it runs. That is the caller's choice and nothing assumes it (FDW-3931).</summary>
    [MessageLogging(EventId = 21014, Level = LogLevel.Warning,
        Message = "Project '{name}' does not say whether it runs: send isEnabled",
        ClientMessage = "Say whether the project runs: send isEnabled")]
    public static partial IGenericMessage ProjectEnablementNotStated(ILogger logger, string name);

    // ═══════════════════════════════════════════════════════════════════════════
    // Update operations (9215-9219)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9215, Level = LogLevel.Debug, Message = "Updating project '{projectId}'")]
    public static partial IGenericMessage UpdatingProject(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9216, Level = LogLevel.Information, Message = "Project '{projectId}' updated")]
    public static partial IGenericMessage ProjectUpdated(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9217, Level = LogLevel.Warning, Message = "Project '{projectId}' not found for update")]
    public static partial IGenericMessage ProjectNotFoundForUpdate(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9218, Level = LogLevel.Error, Message = "Failed to update project '{projectId}': {message}")]
    public static partial IGenericMessage ProjectUpdateFailed(ILogger logger, Guid projectId, string? message);

    // ═══════════════════════════════════════════════════════════════════════════
    // Delete operations (9220-9224)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9220, Level = LogLevel.Debug, Message = "Deleting project '{projectId}'")]
    public static partial IGenericMessage DeletingProject(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9221, Level = LogLevel.Information, Message = "Project '{projectId}' deleted")]
    public static partial IGenericMessage ProjectDeleted(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9222, Level = LogLevel.Warning, Message = "Project '{projectId}' not found for delete")]
    public static partial IGenericMessage ProjectNotFoundForDelete(ILogger logger, Guid projectId);

    [MessageLogging(EventId = 9223, Level = LogLevel.Error, Message = "Failed to delete project '{projectId}': {message}")]
    public static partial IGenericMessage ProjectDeleteFailed(ILogger logger, Guid projectId, string? message);

    // ═══════════════════════════════════════════════════════════════════════════
    // Trigger operations (9225-9229)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 9225, Level = LogLevel.Information, Message = "Triggering ETL node type '{type}' for node '{nodeId}'")]
    public static partial IGenericMessage TriggeringEtlNode(ILogger logger, string type, Guid nodeId);

    [MessageLogging(EventId = 9226, Level = LogLevel.Information, Message = "ETL node '{nodeId}' queued with execution ID '{executionId}'")]
    public static partial IGenericMessage EtlNodeQueued(ILogger logger, Guid nodeId, Guid executionId);

    [MessageLogging(EventId = 9227, Level = LogLevel.Warning, Message = "ETL trigger queue full — node '{nodeId}' rejected")]
    public static partial IGenericMessage EtlTriggerQueueFull(ILogger logger, Guid nodeId);

    [MessageLogging(EventId = 9228, Level = LogLevel.Warning, Message = "ETL trigger: node not found (type='{type}', id='{id}', name='{name}')")]
    public static partial IGenericMessage EtlTriggerNodeNotFound(ILogger logger, string type, string id, string name);

    [MessageLogging(EventId = 9229, Level = LogLevel.Error, Message = "ETL trigger failed for type '{type}': {message}")]
    public static partial IGenericMessage EtlTriggerFailed(ILogger logger, string type, string? message);

    /// <summary>Logs that Project was not found, or is not visible to the caller.</summary>
    [MessageLogging(EventId = 30001, Level = LogLevel.Warning, Message = "Project was not found, or is not visible to the caller", ClientMessage = "Project was not found", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage GetProjectProjectNotFound(ILogger logger);

    /// <summary>Logs that The result read answered a success and no value.</summary>
    [MessageLogging(EventId = 90001, Level = LogLevel.Error, Message = "The result read answered a success and no value", ClientMessage = "The result could not be read", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage ListProjectsResultReturnedNothing(ILogger logger);

    /// <summary>Logs that Project was not found, or is not visible to the caller.</summary>
    [MessageLogging(EventId = 30002, Level = LogLevel.Warning, Message = "Project was not found, or is not visible to the caller", ClientMessage = "Project was not found", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage UpdateProjectProjectNotFound(ILogger logger);

    /// <summary>Logs that Project was not found, or is not visible to the caller.</summary>
    [MessageLogging(EventId = 30003, Level = LogLevel.Warning, Message = "Project was not found, or is not visible to the caller", ClientMessage = "Project was not found", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage DeleteProjectNotFound(ILogger logger);

    /// <summary>Logs that Project projectId was read but could not be mapped for the response.</summary>
    [MessageLogging(EventId = 90002, Level = LogLevel.Error, Message = "Project {projectId} was read but could not be mapped for the response", ClientMessage = "The project could not be mapped for the response", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage GetProjectProjectNotMappable(ILogger logger, Guid projectId);

    /// <summary>Logs that Project 'projectName' was created but could not be mapped for the response.</summary>
    [MessageLogging(EventId = 90003, Level = LogLevel.Error, Message = "Project '{projectName}' was created but could not be mapped for the response", ClientMessage = "The project was created but could not be mapped for the response", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage CreateProjectProjectNotMappable(ILogger logger, string projectName);

    /// <summary>Logs that A project in the list could not be mapped for the response.</summary>
    [MessageLogging(EventId = 90004, Level = LogLevel.Error, Message = "A project in the list could not be mapped for the response", ClientMessage = "A project could not be mapped for the response", TypeCode = new[] { 'P', 'R', 'O', 'J', 'E', 'C', 'T' })]
    public static partial IGenericMessage ListProjectsProjectNotMappable(ILogger logger);

    /// <summary>Logs that Project projectId resolved to a configuration that is not an orchestration node.</summary>
    [MessageLogging(EventId = 90005, Level = LogLevel.Error, Message = "Project {projectId} resolved to a configuration that is not an orchestration node", ClientMessage = "The project is not an orchestration node")]
    public static partial IGenericMessage UpdateProjectResolvedToOtherType(ILogger logger, Guid projectId);

    /// <summary>Logs that Project projectId was updated but could not be mapped for the response.</summary>
    [MessageLogging(EventId = 90006, Level = LogLevel.Error, Message = "Project {projectId} was updated but could not be mapped for the response", ClientMessage = "The project was updated but could not be mapped for the response")]
    public static partial IGenericMessage UpdateProjectProjectNotMappable(ILogger logger, Guid projectId);
}
