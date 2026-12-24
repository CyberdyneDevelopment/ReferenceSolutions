using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.UI.Themes;
using Fdw.UI.Themes.Clients.Models;
using Fdw.UI.Themes.Configuration;
using Fdw.UI.Themes.Endpoints;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceConfiguration.Endpoints.Logging;
using Fdw.Results;
using System;

namespace FdwReferenceConfiguration.Endpoints;

/// <summary>
/// Creates a new theme and persists to database.
/// </summary>
[ExcludeFromCodeCoverage]
public class CreateThemeEndpoint : CreateThemeEndpointBase<CreateThemeRequest, ThemeConfiguration>
{
    private readonly ILogger<CreateThemeEndpoint> _logger;
    // Why: IThemeConfigurationProvider replaces IOptionsMonitor<List<T>> — provides dual-source
    // (ctrl + cfg) theme resolution through ImplementationConfigurationProviderBase pattern.
    private readonly IThemeConfigurationProvider _provider;
    private readonly IDescriptionReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateThemeEndpoint"/> class.
    /// </summary>
    public CreateThemeEndpoint(
        ILogger<CreateThemeEndpoint> logger,
        IThemeConfigurationProvider provider,
        IDescriptionReader reader)
        : base(logger)
    {
        _logger = logger ?? NullLogger<CreateThemeEndpoint>.Instance;
        _provider = provider;
        _reader = reader;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Post("/themes");
        Policies("configurations:write");
        Summary(s =>
        {
            s.Summary = "Create a new theme";
            s.Description = "Creates a new UI theme configuration.";
        });
    }

    protected override string GetThemeName(CreateThemeRequest req) => req.Name;

    // A failed read is returned, never read as a free name; a name no theme holds reads as success with no value (FDW-8232).
    protected override async Task<IGenericResult<bool>> ThemeExists(string name, CancellationToken ct)
    {
        var result = await _provider.Get(name, ct).ConfigureAwait(false);
        return result.IsFailure ? result.ToNewResult<bool>() : GenericResult<bool>.Success(result.Value is not null);
    }

    // Every failure, a refusal of the provider included, is returned, and the base answers it with its own code and status (FDW-8232).
    protected override async Task<IGenericResult<ThemeConfiguration>> CreateTheme(CreateThemeRequest req, CancellationToken ct)
    {
        // A value the request leaves out takes the default theme's (FDW-3823): the default theme is configuration.
        var defaultTheme = await _provider.GetDefault(ct).ConfigureAwait(false);
        if (defaultTheme.IsFailure)
            return defaultTheme.ToNewResult<ThemeConfiguration>();
        if (defaultTheme.Value is not { } theme)
            return GenericResult<ThemeConfiguration>.Failure(defaultTheme.NoValueReason());

        var managed = req.ToManaged(theme);

        ThemeLog.CreatingTheme(_logger, req.Name);

        var saveResult = await _provider.Save(managed, "Theme", managed.Implementation, managed.Name, ct).ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            ThemeLog.ThemePersistenceFailed(_logger, req.Name, saveResult.FailureReason().Message);
            return saveResult.ToNewResult<ThemeConfiguration>();
        }

        ThemeLog.ThemeCreated(_logger, req.Name);
        var mapped = managed.ToDto(_logger);
        if (mapped.IsFailure || mapped.Value is not { } dto)
            return mapped;

        // The provider never fills a description on load; one read answers this theme, and a read that fails fails the route (no text stands in).
        var filled = ThemeDescriptions.Fill<ThemeConfiguration>(_reader, [dto], item => item.Id, (item, text) => item.Description = text);
        return filled.IsFailure ? filled.ToNewResult<ThemeConfiguration>() : GenericResult<ThemeConfiguration>.Success(dto);
    }
}
