using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>ListDocumentDefinitionKinds</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListDocumentDefinitionKindsEndpoint : ListDocumentDefinitionKindsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentDefinitionKindsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public ListDocumentDefinitionKindsEndpoint(ILogger<ListDocumentDefinitionKindsEndpoint> logger)
        : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Policies("organizations:read");
        Summary(s =>
        {
            s.Summary = "List the kinds of document definition the routes know";
            s.Description = "The names a definitions route takes as its kind: the vocabulary a console offers before it lists, saves or removes a definition.";
        });
        Tags("DocumentRecords");
    }
}
