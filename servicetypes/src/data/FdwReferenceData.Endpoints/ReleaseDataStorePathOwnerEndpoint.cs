using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Endpoint to give a path of a data store back to the store (FDW-6967).
/// </summary>
/// <remarks>Behavior lives in the base. This exists so the endpoint has a declared type for its option to name: auto-discovery is off.</remarks>
[ExcludeFromCodeCoverage]
public sealed class ReleaseDataStorePathOwnerEndpoint : ReleaseDataStorePathOwnerEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ReleaseDataStorePathOwnerEndpoint"/> class.</summary>
    /// <param name="ownership">The ownership service.</param>
    public ReleaseDataStorePathOwnerEndpoint(IDataStoreItemOwnership ownership)
        : base(ownership)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
