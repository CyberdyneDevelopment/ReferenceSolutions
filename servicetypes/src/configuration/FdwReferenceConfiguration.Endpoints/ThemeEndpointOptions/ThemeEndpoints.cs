using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;
using Fdw.UI.Themes;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Descriptions;
using Fdw.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Fdw.Services.Settings;

namespace FdwReferenceConfiguration.Endpoints.ThemeEndpointOptions;

/// <summary>The ThemeEndpoints endpoint group.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "ThemeEndpoints")]
[TypeCollection(typeof(ThemeEndpointBase), typeof(IEndpointTypeOption), typeof(ThemeEndpoints))]
public partial class ThemeEndpoints : EndpointTypeCollectionBase<ThemeEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();

    /// <summary>Initializes a new instance of the <see cref="ThemeEndpoints"/> class.</summary>
    public ThemeEndpoints()
    {
        // The domain providers this collection builds, built at start so a refused attach stops the host (FDW-8314).
        AttachesAtStart<ThemeConfigurationProvider>();

        Registration((builder, loggerFactory) =>
        {
            builder.Services.AddSingleton<IThemeImplementationConfigurationProvider, ThemeImplementationConfigurationProvider>(sp => new ThemeImplementationConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<ThemeImplementationConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                SettingsServiceTypes.ConfigurationConnection, "settings", "ThemeConfiguration"));

            builder.Services.TryAddSingleton<ThemeConfigurationProvider>(sp =>
            {
                var domain = new ThemeConfigurationProvider(
                    sp.GetRequiredService<ILogger<ThemeConfigurationProvider>>(),
                    sp.GetRequiredService<IConfigurationGatewayProvider>(),
                    SettingsServiceTypes.ConfigurationConnection, "settings", "Theme",
                    sp.GetRequiredService<IDescriptionWriter>(),
                    // The theme list is searched by name and description in the provider's one query (FDW-8147).
                    sp.GetRequiredService<IDescriptionQueries>(),
                    // Who the caller is: the default theme is written only from the global tenant (FDW-8232); without it every default write is refused.
                    sp.GetRequiredService<IAuthenticationContextAccessor>());
                domain.Register("Theme", sp.GetRequiredService<IThemeImplementationConfigurationProvider>());
                return domain;
            });
            builder.Services.TryAddSingleton<IThemeConfigurationProvider>(sp => sp.GetRequiredService<ThemeConfigurationProvider>());
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });
    }
}
