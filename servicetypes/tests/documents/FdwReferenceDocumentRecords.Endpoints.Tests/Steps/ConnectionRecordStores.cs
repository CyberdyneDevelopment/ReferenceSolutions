using Fdw.Documents.Records;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>
/// Finds the store of the one organization a scenario is about, as <c>DocumentRecordStores</c> does once the organization's assignment and grant are found: the
/// framework's <c>ConnectionDocumentRecordStore</c> over the DocumentRecord connection. Any other organization has no store, and is refused as the framework refuses it.
/// What a host reads from ConfigurationDb to reach the connection (the assignment and the grant) is stood in by this finder; every command the routes send runs on the real connection.
/// </summary>
/// <param name="connection">The DocumentRecord connection to the scratch database.</param>
/// <param name="organizationId">The organization the scenario is about.</param>
/// <param name="tenantId">The tenant that organization belongs to.</param>
internal sealed class ConnectionRecordStores(MsSqlDocumentRecordConnection connection, Guid organizationId, Guid tenantId) : IDocumentRecordStores
{
    /// <inheritdoc />
    public Task<IGenericResult<IDocumentRecordStore>> For(Guid requested, CancellationToken cancellationToken = default) =>
        Task.FromResult(requested == organizationId
            ? GenericResult<IDocumentRecordStore>.Success(
                new ConnectionDocumentRecordStore(connection, organizationId, tenantId, [], NullLogger<ConnectionDocumentRecordStore>.Instance))
            : GenericResult<IDocumentRecordStore>.Failure(
                DocumentRecordResultCodes.ByName("DocumentRecordNotFound"), NullLogger.Instance,
                ResultDetails.Create("OrganizationId", requested.ToString("D"), "Entity", "store", "Id", requested.ToString("D"))));
}
