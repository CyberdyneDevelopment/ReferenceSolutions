using System;
using System.Linq;
using FdwReferenceDataStores.Endpoints;
using FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;
using Shouldly;
using Xunit;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-6319: the host serves the six data option routes because each closure is declared as an option of the container
/// endpoints, the way the host collects every other endpoint; a closure no option declares is never mapped.
/// </summary>
public sealed class DataOptionRouteOptionsTests
{
    public static TheoryData<string, Type> Routes => new()
    {
        { "ListDataOptionTypes", typeof(ListDataOptionTypesEndpoint) },
        { "ListContainerFieldValues", typeof(ListContainerFieldValuesEndpoint) },
        { "ListDataOptionRows", typeof(ListDataOptionRowsEndpoint) },
        { "AddDataOptionRows", typeof(AddDataOptionRowsEndpoint) },
        { "ChangeDataOptionRow", typeof(ChangeDataOptionRowEndpoint) },
        { "RemoveDataOptionRows", typeof(RemoveDataOptionRowsEndpoint) },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void TheContainerEndpointsDeclareTheRoutesClosure(string option, Type closure)
    {
        var declared = DataStoreContainerEndpoints.All().Where(o => string.Equals(o.Name, option, StringComparison.Ordinal)).ToList();

        declared.ShouldHaveSingleItem().EndpointType.ShouldBe(closure);
    }
}
