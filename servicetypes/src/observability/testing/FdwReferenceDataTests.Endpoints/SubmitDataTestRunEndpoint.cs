using System.Diagnostics.CodeAnalysis;
using Fdw.Services.DataTests.Endpoints;
using Fdw.Services.DataTests.Runs;

namespace FdwReferenceDataTests.Endpoints;

/// <summary>
/// Concrete endpoint that submits a run of a saved data test suite (FDW-9927).
/// </summary>
[ExcludeFromCodeCoverage]
public class SubmitDataTestRunEndpoint : SubmitDataTestRunEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SubmitDataTestRunEndpoint"/> class.</summary>
    /// <param name="runs">Runs saved suites.</param>
    public SubmitDataTestRunEndpoint(IDataTestRuns runs)
        : base(runs)
    {
    }
}
