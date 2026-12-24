using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>SaveDocumentDefinition</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class SaveDocumentDefinitionEndpoint : SaveDocumentDefinitionEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SaveDocumentDefinitionEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public SaveDocumentDefinitionEndpoint(
        ILogger<SaveDocumentDefinitionEndpoint> logger,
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
            s.Summary = "Save a definition of one kind";
            s.Description = "Saves the body as a definition of the kind at the organization, or at its tenant with atTenant=true.";
        });
        Tags("DocumentRecords");
    }
}
