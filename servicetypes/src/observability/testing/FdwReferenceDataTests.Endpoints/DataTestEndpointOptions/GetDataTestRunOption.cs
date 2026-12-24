using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataTests.Endpoints.DataTestEndpointOptions;

/// <summary>The GetDataTestRun endpoint.</summary>
[WebMcpTool("get_data_test_run", "Read a data test run: each scenario and step with its outcome and reason.")]
[TypeOption(typeof(DataTestEndpoints), "GetDataTestRun")]
public class GetDataTestRunOption : DataTestEndpointBase<GetDataTestRunEndpoint>
{
}
