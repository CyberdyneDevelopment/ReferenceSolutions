using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceDataTests.Endpoints.DataTestEndpointOptions;

/// <summary>
/// The data test endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "DataTestEndpoints")]
[TypeCollection(typeof(DataTestEndpointBase), typeof(IEndpointTypeOption), typeof(DataTestEndpoints))]
public partial class DataTestEndpoints : EndpointTypeCollectionBase<DataTestEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
