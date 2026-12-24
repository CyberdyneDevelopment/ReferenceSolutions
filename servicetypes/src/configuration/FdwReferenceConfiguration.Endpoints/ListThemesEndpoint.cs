using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Configuration;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.UI.Themes;
using Fdw.UI.Themes.Clients.Models;
using Fdw.UI.Themes.Configuration;
using Fdw.UI.Themes.Endpoints;
using Fdw.Web.RestEndpoints.Pagination;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceConfiguration.Endpoints.Logging;

namespace FdwReferenceConfiguration.Endpoints;

/// <summary>
/// Lists all available themes from database-backed configuration.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListThemesEndpoint : ListThemesEndpointBase<ThemeSummaryPayload>
{
    private readonly ILogger<ListThemesEndpoint> _logger;
    // Why: IThemeConfigurationProvider replaces IOptionsMonitor<List<T>> — provides dual-source
    // (ctrl + cfg) theme resolution through ImplementationConfigurationProviderBase pattern.
    private readonly IThemeConfigurationProvider _provider;
    private readonly IDescriptionReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="ListThemesEndpoint"/> class.
    /// </summary>
    public ListThemesEndpoint(
        ILogger<ListThemesEndpoint> logger,
        IThemeConfigurationProvider provider,
        IDescriptionReader reader)
        : base(logger)
    {
        _logger = logger ?? NullLogger<ListThemesEndpoint>.Instance;
        _provider = provider;
        _reader = reader;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/themes");
        Policies("configurations:read");
        Summary(s =>
        {
            s.Summary = "List available themes";
            s.Description = "Returns a list of all available UI themes.";
        });
    }

    // A failed read is returned, never read as no themes, and the base answers it with its own code and status (FDW-8232). The themes the search selects are read in
    // the provider's one query, which searches their names and, as far as the DescriptionSearchReach setting reaches, their descriptions (FDW-8147). The provider reads
    // no text with its rows, since every sign-in reads a tenant's theme, so the texts are read once below for the themes listed.
    protected override async Task<IGenericResult<IReadOnlyList<ThemeSummaryPayload>>> LoadThemes(ListSearch search, CancellationToken ct)
    {
        ThemeLog.ListingThemes(_logger);

        var all = await _provider.ReadEvery(search.Ids, search.Search, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.Whole, ct).ConfigureAwait(false);
        if (all.IsFailure)
            return all.ToNewResult<IReadOnlyList<ThemeSummaryPayload>>();
        if (all.Value is not { } read)
            return GenericResult<IReadOnlyList<ThemeSummaryPayload>>.Failure(all.NoValueReason());

        var themes = read
            .Select(ThemeConfigurationMapper.ToSummary)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        // The provider never fills a description on load; one read answers the whole list, and a read that fails fails the route (no text stands in).
        var filled = ThemeDescriptions.Fill(_reader, themes, theme => theme.Id, (theme, text) => theme.Description = text);
        if (filled.IsFailure)
            return filled.ToNewResult<IReadOnlyList<ThemeSummaryPayload>>();

        ThemeLog.ThemesRetrieved(_logger, themes.Count);
        return GenericResult<IReadOnlyList<ThemeSummaryPayload>>.Success(themes);
    }
}
