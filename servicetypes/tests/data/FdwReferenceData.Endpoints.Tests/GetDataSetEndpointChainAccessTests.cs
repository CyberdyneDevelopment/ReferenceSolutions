using Fdw.Data.DataSets.Abstractions;
using FdwReferenceDataSets.Endpoints;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-6773: the reference <c>GET /datasets/{name}</c> route takes the service that says who owns a variation, so a host resolves it with the route and the
/// owner of a variation is shown its chain. A route built without one would show nobody.
/// </summary>
public sealed class GetDataSetEndpointChainAccessTests
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataSets.FDW6773")]
    public void TheRouteTakesTheServiceThatSaysWhoOwnsAVariation()
    {
        var parameters = typeof(GetDataSetEndpoint).GetConstructors().ShouldHaveSingleItem().GetParameters();

        parameters.ShouldContain(parameter => parameter.ParameterType == typeof(IVariationChainAccess));
    }
}
