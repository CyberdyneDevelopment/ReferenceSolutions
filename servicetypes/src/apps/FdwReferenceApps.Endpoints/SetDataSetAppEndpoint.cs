using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Data;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Puts a data set in an app, or takes it out of one (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class SetDataSetAppEndpoint : SetMemberAppEndpointBase<IDataSetImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="SetDataSetAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the data set, and holds its app links.</param>
    public SetDataSetAppEndpoint(ILogger<SetDataSetAppEndpoint> logger, DataSetConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "datasets";
}
