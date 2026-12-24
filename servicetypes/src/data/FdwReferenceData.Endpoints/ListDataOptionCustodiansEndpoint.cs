using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataConfigurationRules;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// List the people who may be a data option rule's custodian. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6489 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionCustodiansEndpoint : ListDataOptionCustodiansEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionCustodiansEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="names">The service the route answers through.</param>
    public ListDataOptionCustodiansEndpoint(ILogger<ListDataOptionCustodiansEndpoint> logger, IDataConfigurationRuleNames names)
        : base(logger, names)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
