using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataConfigurationRules;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// List the recorded changes of a container's data option rules. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6571 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionRuleHistoryEndpoint : ListDataOptionRuleHistoryEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionRuleHistoryEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="rules">The rule service the history is read through.</param>
    public ListDataOptionRuleHistoryEndpoint(ILogger<ListDataOptionRuleHistoryEndpoint> logger, IDataConfigurationRules rules)
        : base(logger, rules)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
