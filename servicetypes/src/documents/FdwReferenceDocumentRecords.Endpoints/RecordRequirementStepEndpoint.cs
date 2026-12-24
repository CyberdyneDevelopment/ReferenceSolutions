using System.Diagnostics.CodeAnalysis;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Fdw.Services.Authentication.Abstractions.Security;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDocumentRecords.Endpoints;

/// <summary>Closure for the <c>RecordRequirementStep</c> endpoint.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name, and so the host states the policy the route needs: auto-discovery is off, so a
/// base with no declared concrete compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class RecordRequirementStepEndpoint : RecordRequirementStepEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="RecordRequirementStepEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="stores">Finds an organization's document records.</param>
    /// <param name="caller">Who is signed in.</param>
    public RecordRequirementStepEndpoint(
        ILogger<RecordRequirementStepEndpoint> logger,
        IDocumentRecordStores stores,
        IAuthenticationContextAccessor caller)
        : base(logger, stores, caller)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Policies("organizations:write");
        Summary(s =>
        {
            s.Summary = "Record a step of a requirement";
            s.Description = "Records the step as the signed-in caller.";
        });
        Tags("DocumentRecords");
    }
}
