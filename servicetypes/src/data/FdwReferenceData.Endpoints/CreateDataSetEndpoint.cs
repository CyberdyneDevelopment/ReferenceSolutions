using Microsoft.Extensions.Logging;
using Fdw.Data.DataSets.Abstractions;
using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to create a new DataSet.</summary>
[ExcludeFromCodeCoverage]
public class CreateDataSetEndpoint : CreateDataSetEndpointBase
{
    /// <inheritdoc />
    public CreateDataSetEndpoint(
        IDataSetConfigurationProvider dataSetProvider,
        ICategoryConfigurationProvider categories,
        IAuthenticationContextAccessor authContext,
        IDataStoreConfigurationProvider dataStores,
        ILogger<CreateDataSetEndpoint> logger)
        : base(logger, dataSetProvider, categories, authContext, dataStores) {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
