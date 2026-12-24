using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataConfigurationRules;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// List the data option rules of a container, current or removed. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6489 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionRulesEndpoint : ListDataOptionRulesEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionRulesEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="rules">The service the route answers through.</param>
    /// <param name="names">The service the route answers through.</param>
    public ListDataOptionRulesEndpoint(ILogger<ListDataOptionRulesEndpoint> logger, IDataConfigurationRules rules, IDataConfigurationRuleNames names)
        : base(logger, rules, names)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
