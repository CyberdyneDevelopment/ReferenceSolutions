using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>ListDocumentDefinitions</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListDocumentDefinitionsEndpoint : ListDocumentDefinitionsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentDefinitionsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public ListDocumentDefinitionsEndpoint(
        ILogger<ListDocumentDefinitionsEndpoint> logger,
        IDocumentRecordStores stores)
        : base(logger, stores)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Policies("organizations:read");
        Summary(s =>
        {
            s.Summary = "List an organization's definitions of one kind";
            s.Description = "The platform's, the tenant's and the organization's rows of the kind, each with its level and whether it is in force.";
        });
        Tags("DocumentRecords");
    }
}
