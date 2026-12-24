using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataTests.Endpoints.DataTestEndpointOptions;

/// <summary>The CancelDataTestRun endpoint.</summary>
[WebMcpTool("cancel_data_test_run", "Cancel a running data test run.")]
[TypeOption(typeof(DataTestEndpoints), "CancelDataTestRun")]
public class CancelDataTestRunOption : DataTestEndpointBase<CancelDataTestRunEndpoint>
{
}
