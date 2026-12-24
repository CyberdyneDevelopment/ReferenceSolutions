using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>RemoveDocumentDefinition</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class RemoveDocumentDefinitionEndpoint : RemoveDocumentDefinitionEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="RemoveDocumentDefinitionEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public RemoveDocumentDefinitionEndpoint(
        ILogger<RemoveDocumentDefinitionEndpoint> logger,
        IDocumentRecordStores stores)
        : base(logger, stores)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Policies("organizations:write");
        Summary(s =>
        {
            s.Summary = "Remove a definition of one kind";
            s.Description = "Removes one definition of the kind from the organization, or from its tenant with atTenant=true.";
        });
        Tags("DocumentRecords");
    }
}
