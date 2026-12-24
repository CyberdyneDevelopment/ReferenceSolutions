using System.Diagnostics.CodeAnalysis;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.DataTests.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataTests.Endpoints;

/// <summary>
/// Concrete endpoint that cancels a data test run on the host that holds it (FDW-9940).
/// </summary>
[ExcludeFromCodeCoverage]
public class CancelDataTestRunEndpoint : CancelDataTestRunEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CancelDataTestRunEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="tracker">The execution tracker.</param>
    /// <param name="runControl">Stops the run.</param>
    /// <param name="userNames">The caller's name, recorded with the cancel.</param>
    public CancelDataTestRunEndpoint(
        ILogger<CancelDataTestRunEndpoint> logger, IExecutionTracker tracker, IExecutionRunControl runControl, IUserNames userNames)
        : base(logger, tracker, runControl, userNames)
    {
    }
}
