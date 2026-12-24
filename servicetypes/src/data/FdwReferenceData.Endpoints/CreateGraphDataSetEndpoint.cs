using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to create a Graph data set (FDW-5287): <c>POST /datasets/graph</c>.</summary>
[ExcludeFromCodeCoverage]
public class CreateGraphDataSetEndpoint : CreateGraphDataSetEndpointBase
{
    /// <inheritdoc />
    public CreateGraphDataSetEndpoint(
        IDataSetConfigurationProvider dataSetProvider, ICategoryConfigurationProvider categories, IDataStoreConfigurationProvider dataStores,
        IAuthenticationContextAccessor authContext, ILogger<CreateGraphDataSetEndpoint> logger)
        : base(logger, dataSetProvider, categories, dataStores, authContext)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
