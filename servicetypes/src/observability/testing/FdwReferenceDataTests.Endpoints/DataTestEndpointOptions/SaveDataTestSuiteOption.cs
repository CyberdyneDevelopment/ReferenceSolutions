using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataTests.Endpoints.DataTestEndpointOptions;

/// <summary>The SaveDataTestSuite endpoint.</summary>
[WebMcpTool("save_data_test_suite", "Save a data test suite written in Gherkin and list the steps no keyword reads.")]
[TypeOption(typeof(DataTestEndpoints), "SaveDataTestSuite")]
public class SaveDataTestSuiteOption : DataTestEndpointBase<SaveDataTestSuiteEndpoint>
{
}
