using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>The definitions of one kind an organization's store holds, in memory, as the store reads them: the platform's, the tenant's and the organization's own.</summary>
/// <typeparam name="T">The kind of definition.</typeparam>
internal sealed class InMemoryDefinitions<T> : IDocumentDefinitions<T>
    where T : IScopedDefinition
{
    /// <summary>Gets the rows the store holds.</summary>
    public List<T> Held { get; } = [];

    /// <summary>Gets or sets the code of the definition the store refuses to save, because a level above locked it; null when it refuses none.</summary>
    public string? RefusesToSave { get; set; }

    /// <summary>Gets or sets the code of the definition the store refuses to remove, because a level above locked it; null when it refuses none.</summary>
    public string? RefusesToRemove { get; set; }

    /// <inheritdoc />
    public Task<IGenericResult<IReadOnlyList<T>>> Rows(Guid tenantId, Guid? organizationId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IGenericResult<IReadOnlyList<T>>>(GenericResult<IReadOnlyList<T>>.Success(
            [.. Held.Where(row => (row.TenantId is null && row.OrganizationId is null)
                || (row.TenantId == tenantId && (row.OrganizationId is null || row.OrganizationId == organizationId)))]));

    /// <inheritdoc />
    public Task<IGenericResult> Save(T definition, CancellationToken cancellationToken = default)
    {
        if (string.Equals(definition.Code, RefusesToSave, StringComparison.Ordinal))
            return Task.FromResult(Locked(definition.Code));

        Held.RemoveAll(row => row.Id == definition.Id);
        Held.Add(definition);
        return Task.FromResult<IGenericResult>(GenericResult.Success());
    }

    /// <inheritdoc />
    public Task<IGenericResult> Remove(Guid tenantId, Guid? organizationId, Guid definitionId, CancellationToken cancellationToken = default)
    {
        var found = Held.FirstOrDefault(row => row.Id == definitionId && row.TenantId == tenantId && row.OrganizationId == organizationId);
        if (found is not null && string.Equals(found.Code, RefusesToRemove, StringComparison.Ordinal))
            return Task.FromResult(Locked(found.Code));

        Held.RemoveAll(row => row.Id == definitionId && row.TenantId == tenantId && row.OrganizationId == organizationId);
        return Task.FromResult<IGenericResult>(GenericResult.Success());
    }

    private static IGenericResult Locked(string code) =>
        GenericResult.Failure(
            DocumentRecordResultCodes.ByName("DocumentDefinitionLocked"), NullLogger.Instance,
            ResultDetails.Create("Kind", typeof(T).Name, "Code", code, "Level", DefinitionLevels.Platform)
                .With("Reason", "the platform locked it"));
}
