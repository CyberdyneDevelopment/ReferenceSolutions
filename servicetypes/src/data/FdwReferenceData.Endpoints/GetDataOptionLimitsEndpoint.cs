using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataConfigurationRules;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Get the field lengths of data option rules and values. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6575 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetDataOptionLimitsEndpoint : GetDataOptionLimitsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetDataOptionLimitsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="rules">The rule service the limits are read through.</param>
    public GetDataOptionLimitsEndpoint(ILogger<GetDataOptionLimitsEndpoint> logger, IDataConfigurationRules rules)
        : base(logger, rules)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
