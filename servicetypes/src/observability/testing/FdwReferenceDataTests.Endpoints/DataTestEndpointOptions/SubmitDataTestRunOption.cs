using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataTests.Endpoints.DataTestEndpointOptions;

/// <summary>The SubmitDataTestRun endpoint.</summary>
[WebMcpTool("run_data_test_suite", "Start a run of a saved data test suite and get the run id.")]
[TypeOption(typeof(DataTestEndpoints), "SubmitDataTestRun")]
public class SubmitDataTestRunOption : DataTestEndpointBase<SubmitDataTestRunEndpoint>
{
}
