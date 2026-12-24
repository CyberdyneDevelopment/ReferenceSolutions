using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Data;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps a data set is in (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class ListDataSetAppsEndpoint : ListMemberAppsEndpointBase<IDataSetImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="ListDataSetAppsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the data set, and holds its app links.</param>
    public ListDataSetAppsEndpoint(ILogger<ListDataSetAppsEndpoint> logger, DataSetConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "datasets";
}
