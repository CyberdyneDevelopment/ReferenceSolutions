using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>GetDocumentRecord</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class GetDocumentRecordEndpoint : GetDocumentRecordEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetDocumentRecordEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public GetDocumentRecordEndpoint(
        ILogger<GetDocumentRecordEndpoint> logger,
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
            s.Summary = "Read one document of an organization";
            s.Description = "The document with its title, state, effective date, upload time and the record it is attached to; a document the organization does not have is refused as not found.";
        });
        Tags("DocumentRecords");
    }
}
