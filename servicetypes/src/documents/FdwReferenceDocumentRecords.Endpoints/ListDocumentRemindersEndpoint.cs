using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>ListDocumentReminders</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListDocumentRemindersEndpoint : ListDocumentRemindersEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentRemindersEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    public ListDocumentRemindersEndpoint(
        ILogger<ListDocumentRemindersEndpoint> logger,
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
            s.Summary = "List the reminders sent for a document";
            s.Description = "The reminders the log holds for the document.";
        });
        Tags("DocumentRecords");
    }
}
