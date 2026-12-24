using System;
using System.Linq;
using FdwReferenceDataStores.Endpoints;
using FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;
using Shouldly;
using Xunit;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-6348: the host serves the 17 data option rule routes of FDW-6339's contract because each closure is declared as an option of
/// the container endpoints; a closure no option declares is never mapped.
/// </summary>
public sealed class DataOptionRuleRouteOptionsTests
{
    public static TheoryData<string, Type> Routes => new()
    {
        { "ListDataOptionRules", typeof(ListDataOptionRulesEndpoint) },
        { "GetDataOptionRule", typeof(GetDataOptionRuleEndpoint) },
        { "AddDataOptionRule", typeof(AddDataOptionRuleEndpoint) },
        { "ChangeDataOptionRule", typeof(ChangeDataOptionRuleEndpoint) },
        { "SwitchDataOptionRule", typeof(SwitchDataOptionRuleEndpoint) },
        { "RemoveDataOptionRule", typeof(RemoveDataOptionRuleEndpoint) },
        { "RestoreDataOptionRule", typeof(RestoreDataOptionRuleEndpoint) },
        { "AddDataOptionValues", typeof(AddDataOptionValuesEndpoint) },
        { "ChangeDataOptionValue", typeof(ChangeDataOptionValueEndpoint) },
        { "RemoveDataOptionValues", typeof(RemoveDataOptionValuesEndpoint) },
        { "ListDataOptionRuleHistory", typeof(ListDataOptionRuleHistoryEndpoint) },
        { "GetDataOptionLimits", typeof(GetDataOptionLimitsEndpoint) },
        { "GetDataOptionTree", typeof(GetDataOptionTreeEndpoint) },
        { "CheckDataOptionPath", typeof(CheckDataOptionPathEndpoint) },
        { "ListDataOptionCustodians", typeof(ListDataOptionCustodiansEndpoint) },
        { "ListDataOptionOwners", typeof(ListDataOptionOwnersEndpoint) },
        { "ListDataOptionPermissions", typeof(ListDataOptionPermissionsEndpoint) },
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
