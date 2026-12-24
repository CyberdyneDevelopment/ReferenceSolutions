using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreEndpointOptions;

/// <summary>The ConnectDataStore endpoint.</summary>
[WebMcpTool("connect_data_store", "Give an abstract data store a connection, which makes it real.")]
[TypeOption(typeof(DataStoreEndpoints), "ConnectDataStore")]
public class ConnectDataStoreOption : DataStoreEndpointBase<ConnectDataStoreEndpoint>
{
}
