using System.Diagnostics.CodeAnalysis;
using Fdw.Services.DataTests.Endpoints;
using Fdw.Services.DataTests;

namespace FdwReferenceDataTests.Endpoints;

/// <summary>
/// Concrete endpoint that saves a data test suite (FDW-9927).
/// </summary>
[ExcludeFromCodeCoverage]
public class SaveDataTestSuiteEndpoint : SaveDataTestSuiteEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SaveDataTestSuiteEndpoint"/> class.</summary>
    /// <param name="suites">The saved suites.</param>
    public SaveDataTestSuiteEndpoint(IDataTestSuiteConfigurationProvider suites)
        : base(suites)
    {
    }
}
