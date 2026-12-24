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

namespace FdwReferenceConfiguration.Endpoints;

/// <summary>
/// Updates an existing theme in database-backed configuration.
/// </summary>
[ExcludeFromCodeCoverage]
public class UpdateThemeEndpoint : UpdateThemeEndpointBase<UpdateThemeByNameRequest, ThemeConfiguration>
{
    private readonly ILogger<UpdateThemeEndpoint> _logger;
    private readonly IThemeConfigurationProvider _provider;
    private readonly IDescriptionReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateThemeEndpoint"/> class.
    /// </summary>
    public UpdateThemeEndpoint(
        ILogger<UpdateThemeEndpoint> logger,
        IThemeConfigurationProvider provider,
        IDescriptionReader reader)
        : base(logger)
    {
        _logger = logger ?? NullLogger<UpdateThemeEndpoint>.Instance;
        _provider = provider;
        _reader = reader;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Patch("/themes/{Name}");
        Policies("configurations:write");
        Summary(s =>
        {
            s.Summary = "Update a theme";
            s.Description = "Updates an existing UI theme configuration.";
        });
    }

    protected override string GetThemeName(UpdateThemeByNameRequest req) => req.Name;

    // A failed read is returned, never read as a theme that is not there; the base answers every failure with its own code and status (FDW-8232).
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

        ThemeLog.UpdatingTheme(_logger, found.Name);

        // Why: return the DTO so the base class can call ApplyUpdate — the stored theme is read again in ApplyUpdate where we need both the request and
        // the record. No description is read here: this lookup only finds the theme (the answer is built after the update, which reads once).
        var theme = found.ToDto(_logger);
        if (theme.IsFailure)
            return theme.ToNewResult<ThemeConfiguration?>();
        return theme.Value is { } dto ? GenericResult<ThemeConfiguration?>.Success(dto) : GenericResult<ThemeConfiguration?>.Failure(theme.NoValueReason());
    }

    // Every failure, the provider's refusal of a named tenant's default theme write (THEMES-102951, 403) included, is returned with its own code.
    protected override async Task<IGenericResult<ThemeConfiguration>> ApplyUpdate(UpdateThemeByNameRequest req, ThemeConfiguration existing, CancellationToken ct)
    {
        var result = await _provider.Get(req.Name, ct).ConfigureAwait(false);
        if (result.IsFailure)
            return result.ToNewResult<ThemeConfiguration>();

        if (result.Value is not { } stored)
            return GenericResult<ThemeConfiguration>.Failure(UIThemesAnswerLog.UpdateThemeNotFound(_logger));

        stored.ApplyUpdate(req);

        var saveResult = await _provider.Update(stored, "Theme", stored.Implementation, stored.Name, ct).ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            ThemeLog.ThemePersistenceFailed(_logger, stored.Name, saveResult.FailureReason().Message);
            return saveResult.ToNewResult<ThemeConfiguration>();
        }

        ThemeLog.ThemeUpdated(_logger, stored.Name);
        var theme = stored.ToDto(_logger);
        if (theme.IsFailure || theme.Value is not { } dto)
            return theme;

        // The provider never fills a description on load; one read answers this theme, and a read that fails fails the route (no text stands in).
        var filled = ThemeDescriptions.Fill<ThemeConfiguration>(_reader, [dto], item => item.Id, (item, text) => item.Description = text);
        return filled.IsFailure ? filled.ToNewResult<ThemeConfiguration>() : GenericResult<ThemeConfiguration>.Success(dto);
    }
}
