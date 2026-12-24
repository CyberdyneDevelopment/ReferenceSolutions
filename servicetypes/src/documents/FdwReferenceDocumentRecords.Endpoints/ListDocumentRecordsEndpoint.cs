using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>ListDocumentRecords</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListDocumentRecordsEndpoint : ListDocumentRecordsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentRecordsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public ListDocumentRecordsEndpoint(
        ILogger<ListDocumentRecordsEndpoint> logger,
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
            s.Summary = "List an organization's documents of one document type";
            s.Description = "The documents of the type named by the documentType query parameter, each with its title, state, effective date, upload time and the record it is attached to. A call without a document type is refused.";
        });
        Tags("DocumentRecords");
    }
}
