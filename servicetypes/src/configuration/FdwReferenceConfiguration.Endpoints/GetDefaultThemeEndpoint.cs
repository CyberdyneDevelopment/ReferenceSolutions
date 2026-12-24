using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.UI.Themes;
using Fdw.UI.Themes.Clients.Models;
using Fdw.UI.Themes.Configuration;
using Fdw.UI.Themes.Endpoints;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceConfiguration.Endpoints.Logging;

namespace FdwReferenceConfiguration.Endpoints;

/// <summary>
/// Gets the default theme from database-backed configuration.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetDefaultThemeEndpoint : GetDefaultThemeEndpointBase<ThemeConfiguration>
{
    private readonly ILogger<GetDefaultThemeEndpoint> _logger;
    private readonly IThemeConfigurationProvider _provider;
    private readonly IDescriptionReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetDefaultThemeEndpoint"/> class.
    /// </summary>
    public GetDefaultThemeEndpoint(
        ILogger<GetDefaultThemeEndpoint> logger,
        IThemeConfigurationProvider provider,
        IDescriptionReader reader)
        : base(logger)
    {
        _logger = logger ?? NullLogger<GetDefaultThemeEndpoint>.Instance;
        _provider = provider;
        _reader = reader;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/themes/default");
        Policies("configurations:read");
        Summary(s =>
        {
            s.Summary = "Get default theme";
            s.Description = "Returns the current default theme configuration.";
        });
    }

    protected override async Task<IGenericResult<ThemeConfiguration>> LoadDefaultTheme(CancellationToken ct)
    {
        ThemeLog.GettingDefaultTheme(_logger);

        var found = await _provider.GetDefault(ct).ConfigureAwait(false);
        if (!found.IsSuccess || found.Value is not { } managed)
        {
            return found.ToNewResult<ThemeConfiguration>();
        }

        var mapped = managed.ToDto(_logger);
        if (mapped.IsFailure || mapped.Value is not { } dto)
        {
            return mapped;
        }

        // The provider never fills a description on load; one read answers this theme, and a read that fails fails the route (no text stands in).
        var filled = await _reader.Fill<ThemeConfiguration>(
            ThemeDescriptionType.OptionName, DescriptionTextSubType.OptionName, [dto], item => item.Id, (item, text) => item.Description = text, ct).ConfigureAwait(false);
        return filled.IsFailure ? filled.ToNewResult<ThemeConfiguration>() : mapped;
    }
}
