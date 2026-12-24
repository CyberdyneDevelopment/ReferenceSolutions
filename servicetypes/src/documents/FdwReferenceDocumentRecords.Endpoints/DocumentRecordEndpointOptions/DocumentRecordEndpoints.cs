using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>
/// This app's document record endpoints. Membership of this collection IS the route table: an endpoint class with no option here compiles and 404s.
/// </summary>
/// <remarks>
/// The collection registers nothing. The routes take <c>IDocumentRecordStores</c> from the host, which <c>Fdw.Services.Connections</c> registers: it finds an
/// organization's store through the organization's connection assignment and grant for the purpose <c>DocumentRecords</c>, so a call answers once the organization has them.
/// </remarks>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "DocumentRecordEndpoints")]
[TypeCollection(typeof(DocumentRecordEndpointBase), typeof(IEndpointTypeOption), typeof(DocumentRecordEndpoints))]
public partial class DocumentRecordEndpoints : EndpointTypeCollectionBase<DocumentRecordEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
