using Fdw.Collections.Attributes;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints.Logging;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The ListDataSets endpoint.</summary>
[WebMcpTool("list_data_sets", "List data sets.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "ListDataSets")]
public class ListDataSetsOption : DataSetEndpointBase<ListDataSetsEndpoint>
{
    /// <summary>Initializes a new instance of the <see cref="ListDataSetsOption"/> class.</summary>
    /// <remarks>
    /// The endpoint reads each data set's status, and the status takes the latest run of each writing pipeline from <see cref="IDataSetWriterRuns"/>, which the Graph pipeline type registers.
    /// A host that serves this endpoint without it stops at Initialize, naming it (FDW-4657), and not at the first request.
    /// </remarks>
    public ListDataSetsOption()
    {
        Requires<IDataSetWriterRuns>(DataSetEndpointLog.DataSetWriterRunsNotRegistered);
    }
}
