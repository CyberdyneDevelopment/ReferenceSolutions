using System.Diagnostics.CodeAnalysis;
using Fdw.Services.DataTests.Endpoints;
using Fdw.Services.DataTests.Runs;

namespace FdwReferenceDataTests.Endpoints;

/// <summary>
/// Concrete endpoint that reads a data test run (FDW-9927).
/// </summary>
[ExcludeFromCodeCoverage]
public class GetDataTestRunEndpoint : GetDataTestRunEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetDataTestRunEndpoint"/> class.</summary>
    /// <param name="runs">Runs saved suites.</param>
    public GetDataTestRunEndpoint(IDataTestRuns runs)
        : base(runs)
    {
    }
}
