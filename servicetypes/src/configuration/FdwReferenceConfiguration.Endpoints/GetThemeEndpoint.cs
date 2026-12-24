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
/// Gets a specific theme by name from database-backed configuration.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetThemeEndpoint : GetThemeEndpointBase<ThemeConfiguration>
{
    private readonly ILogger<GetThemeEndpoint> _logger;
    private readonly IThemeConfigurationProvider _provider;
    private readonly IDescriptionReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetThemeEndpoint"/> class.
    /// </summary>
    public GetThemeEndpoint(
        ILogger<GetThemeEndpoint> logger,
        IThemeConfigurationProvider provider,
        IDescriptionReader reader)
        : base(logger)
    {
        _logger = logger ?? NullLogger<GetThemeEndpoint>.Instance;
        _provider = provider;
        _reader = reader;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/themes/{Name}");
        Policies("configurations:read");
        Summary(s =>
        {
            s.Summary = "Get theme by name";
            s.Description = "Returns the full configuration for a specific theme.";
        });
    }

    // Every failure is returned, and the base answers it with its own code and status (FDW-8232); a failed read is not a theme that is not there.
    protected override async Task<IGenericResult<ThemeConfiguration?>> FindTheme(string name, CancellationToken ct)
    {
        var result = await _provider.Get(name, ct).ConfigureAwait(false);
        if (result.IsFailure)
            return result.ToNewResult<ThemeConfiguration?>();

        if (result.Value is not { } found)
        {
            ThemeLog.ThemeNotFound(_logger, name);
            return GenericResult<ThemeConfiguration?>.Success(null);
        }

        ThemeLog.GettingTheme(_logger, found.Name);
        var theme = found.ToDto(_logger);
        if (theme.IsFailure)
            return theme.ToNewResult<ThemeConfiguration?>();
        if (theme.Value is not { } dto)
            return GenericResult<ThemeConfiguration?>.Failure(theme.NoValueReason());

        // The provider never fills a description on load; one read answers this theme, and a read that fails fails the route (no text stands in).
        var filled = ThemeDescriptions.Fill<ThemeConfiguration>(_reader, [dto], item => item.Id, (item, text) => item.Description = text);
        return filled.IsFailure ? filled.ToNewResult<ThemeConfiguration?>() : GenericResult<ThemeConfiguration?>.Success(dto);
    }
}
