using System.Linq;
using Fdw.Collections;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Notifications;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Outbound;
using FdwReferenceNotifications.Teams;
using Fdw.ServiceTypes.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Settings;

namespace FdwReferenceNotifications.Teams.Registration;

/// <summary>
/// The Teams notification service type. This is what makes Teams reachable through the
/// notification provider — without it the service exists but nothing can resolve it.
/// </summary>
[Implementation(typeof(NotificationServiceTypes), "Teams")]
public sealed class TeamsNotificationType
    : NotificationTypeBase<INotificationService, ITeamsNotificationFactory, TeamsNotificationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="TeamsNotificationType"/> class.</summary>
    public TeamsNotificationType()
        : base(
            name: "Teams",
            channelName: "Teams",
            displayName: "Microsoft Teams Notifications",
            description: "Send notifications via Microsoft Teams webhook",
            settings:
            [
                new("DefaultWebhookUrl", NotificationSettingTypes.Text, true, false),
                new("TimeoutSeconds", NotificationSettingTypes.Number, false, false) { DefaultSetting = DefaultValueSettings.DefaultTeamsTimeoutSeconds },
                new("UseAdaptiveCards", NotificationSettingTypes.Flag, false, false) { DefaultSetting = DefaultValueSettings.DefaultTeamsUseAdaptiveCards },
            ],
            defaultContainerName: "TeamsNotificationConfiguration")
    {
        Configuration(builder =>
        {
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        Registration((builder, loggerFactory) =>
        {
            // Why: a Teams message goes to an address a caller stated (the channel's webhook address, or a recipient a send names), so the client it
            // is posted with is made under one name whose handler calls only the addresses the platform administrator allows, checked where the
            // host connects: a channel stored before the check, and a recipient a send names, are refused too (FDW-9245).
            builder.Services.AddHttpClient(TeamsNotificationService.ClientName)
                .ConfigurePrimaryHttpMessageHandler(sp => OutboundAddressHandlers.Create(sp.GetRequiredService<IOutboundAddressPolicy>()));

            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ITeamsNotificationFactory), typeof(TeamsNotificationFactory), ServiceLifetime.Singleton));
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ITeamsNotificationProvider), typeof(TeamsNotificationProvider), ServiceLifetime.Singleton));

            // Why a named provider and not ImplementationConfigurationProviderBase closed over its generics:
            // the name is what lets the seam below point at something. Without it every consumer
            // that wants this domain's configuration has to name the generic closure itself, and
            // the gateway that provider was constructed with shows through at each of those sites.
            builder.Services.AddSingleton<ITeamsNotificationConfigurationProvider, TeamsNotificationConfigurationProvider>(sp => new TeamsNotificationConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<TeamsNotificationConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                NotificationServiceTypes.ConfigurationConnection, PathName, Container));

            // Decorate the domain's own AddScoped<INotificationServiceProvider> registration --
            // already in builder.Services by the time this runs, since NotificationServiceTypes'
            // own Registration body sets it up before running the option loop.
            var existing = builder.Services.Single(d => d.ServiceType == typeof(INotificationServiceProvider));
            builder.Services.Remove(existing);
            builder.Services.AddScoped<INotificationServiceProvider>(sp =>
            {
                var provider = (INotificationServiceProvider)existing.ImplementationFactory!(sp);

                var factoryResult = provider.Register(Name, () => sp.GetRequiredService<ITeamsNotificationProvider>());
                if (!factoryResult.IsSuccess)
                {
                    ServiceTypeLog.OptionFactoryRegistrationFailed(
                        sp.GetService<ILoggerFactory>()?.CreateLogger<TeamsNotificationType>() ?? NullLogger<TeamsNotificationType>.Instance,
                        nameof(TeamsNotificationType), Name, nameof(ITeamsNotificationProvider), factoryResult.CurrentMessage);
                }

                return provider;
            });

            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        // INotificationConfigurationProvider is Singleton, so root's Initialize call reaches the
        // same instance every later resolution sees -- unlike the domain SERVICE provider above,
        // this one is safe to populate once, here, unmodified.
        Initialization((host, loggerFactory) =>
        {
            var services = host.Services;
            services.GetRequiredService<INotificationConfigurationProvider>()
                .Register(Name, services.GetRequiredService<ITeamsNotificationConfigurationProvider>());
            return GenericResult<IHost>.Success(host);
        });
    }

    /// <inheritdoc />
    public override INotificationImplementationConfiguration NewConfiguration() => new TeamsNotificationConfiguration();

    /// <inheritdoc/>
    /// <remarks>The address a Teams channel calls is its default webhook address; a recipient a send states is judged where the host connects. (FDW-9245)</remarks>
    protected override Fdw.Results.IGenericResult<global::System.Collections.Generic.IReadOnlyList<global::System.Uri>> DecideAddressesCalled(TeamsNotificationConfiguration configuration, Microsoft.Extensions.Logging.ILogger logger)
        => HttpAddressCalled(configuration.Name, configuration.DefaultWebhookUrl, logger);
}
