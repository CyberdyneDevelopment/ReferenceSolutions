using System.Linq;
using Fdw.Collections;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Notifications;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Outbound;
using Fdw.ServiceTypes.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Results;
using Fdw.Services.Settings;

namespace FdwReferenceNotifications.Webhook.Registration;

/// <summary>
/// ServiceType definition for webhook notification services.
/// Handles three-phase registration lifecycle.
/// </summary>
/// <remarks>
/// <para>
/// This type is discovered via the <see cref="ImplementationAttribute"/> and registered
/// with the <see cref="NotificationServiceTypes"/> collection by the source generator.
/// </para>
/// <para>
/// Configuration is loaded from "Notifications:Webhook:{index}" sections in appsettings.json:
/// <code>
/// {
///   "Notifications": {
///     "Webhook": [
///       {
///         "Name": "OrderAlerts",
///         "NotificationType": "Webhook",
///         "IsEnabled": true,
///         "Url": "https://hooks.example.com/notify",
///         "Method": "POST",
///         "ContentType": "application/json",
///         "RetryCount": 3,
///         "TimeoutSeconds": 30
///       }
///     ]
///   }
/// }
/// </code>
/// </para>
/// </remarks>
[Implementation(typeof(NotificationServiceTypes), "Webhook")]
public sealed class WebhookNotificationType
    : NotificationTypeBase<INotificationService, IWebhookNotificationFactory, WebhookNotificationConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookNotificationType"/> class.
    /// Instance is created by source generator in NotificationServiceTypes collection.
    /// </summary>
    public WebhookNotificationType()
        : base(
            name: "Webhook",
            channelName: "Webhook",
            displayName: "Webhook Notifications",
            description: "Send notifications via generic HTTP webhook",
            settings:
            [
                new("Url", NotificationSettingTypes.Text, true, false),
                new("Method", NotificationSettingTypes.Text, false, false) { DefaultSetting = DefaultValueSettings.DefaultWebhookMethod },
                new("ContentType", NotificationSettingTypes.Text, false, false) { DefaultSetting = DefaultValueSettings.DefaultWebhookContentType },
                new("PayloadTemplate", NotificationSettingTypes.Text, false, false),
                new("RetryCount", NotificationSettingTypes.Number, false, false) { DefaultSetting = DefaultValueSettings.DefaultWebhookRetryCount },
                new("TimeoutSeconds", NotificationSettingTypes.Number, false, false) { DefaultSetting = DefaultValueSettings.DefaultWebhookTimeoutSeconds },
            ],
            defaultContainerName: "WebhookNotificationConfiguration")
    {
        Configuration(builder =>
        {

    
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        Registration((builder, loggerFactory) =>
        {

            // Why: the service reaches the receiver through a client from the factory; registering it here keeps the type working in any
            // host that references it (the ETL host fires the run-end notifications), instead of leaning on a neighbouring type to have added it.
            builder.Services.AddHttpClient();

            // Why: the receiver's address is stated by whoever makes the service, so the client sends only to an address the platform administrator allows (FDW-9223).
            builder.Services
                .AddHttpClient(WebhookNotificationService.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(provider => OutboundAddressHandlers.Create(provider.GetRequiredService<IOutboundAddressPolicy>()));

            // Why: the service looks up the secret manager a stated reference names in the platform's scope, which is set on this accessor (FDW-9246).
            builder.Services.TryAddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();

            // Factory — DI handles all constructor dependencies
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IWebhookNotificationFactory), typeof(WebhookNotificationFactory), ServiceLifetime.Singleton));
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IWebhookNotificationProvider), typeof(WebhookNotificationProvider), ServiceLifetime.Singleton));

            // Why: the gateway is resolved per call, so cfg resolution is deferred to first runtime query, avoiding
            // circular dependency with the DataGateway that hasn't been built yet at registration time.
            // DataStore flows from TypeCollection.Configure() so the connection is never hardcoded here.
            // Why a named provider and not ImplementationConfigurationProviderBase closed over its generics:
            // the name is what lets the seam below point at something. Without it every consumer
            // that wants this domain's configuration has to name the generic closure itself, and
            // the gateway that provider was constructed with shows through at each of those sites.
            builder.Services.AddSingleton<IWebhookNotificationConfigurationProvider, WebhookNotificationConfigurationProvider>(sp => new WebhookNotificationConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<WebhookNotificationConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                NotificationServiceTypes.ConfigurationConnection, "notify", "WebhookNotificationConfiguration"));

            // Decorate the domain's own AddScoped<INotificationServiceProvider> registration --
            // already in builder.Services by the time this runs, since NotificationServiceTypes'
            // own Registration body sets it up before running the option loop.
            var existing = builder.Services.Single(d => d.ServiceType == typeof(INotificationServiceProvider));
            builder.Services.Remove(existing);
            builder.Services.AddScoped<INotificationServiceProvider>(sp =>
            {
                var provider = (INotificationServiceProvider)existing.ImplementationFactory!(sp);

                var factoryResult = provider.Register(Name, () => sp.GetRequiredService<IWebhookNotificationProvider>());
                if (!factoryResult.IsSuccess)
                {
                    ServiceTypeLog.OptionFactoryRegistrationFailed(
                        sp.GetService<ILoggerFactory>()?.CreateLogger<WebhookNotificationType>() ?? NullLogger<WebhookNotificationType>.Instance,
                        nameof(WebhookNotificationType), Name, nameof(IWebhookNotificationProvider), factoryResult.CurrentMessage);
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
                .Register(Name, services.GetRequiredService<IWebhookNotificationConfigurationProvider>());
            return GenericResult<IHost>.Success(host);
        });
    }

    /// <inheritdoc />
    public override INotificationImplementationConfiguration NewConfiguration() => new WebhookNotificationConfiguration();

    /// <inheritdoc/>
    /// <remarks>The address a webhook channel calls is its URL. (FDW-9245)</remarks>
    protected override Fdw.Results.IGenericResult<global::System.Collections.Generic.IReadOnlyList<global::System.Uri>> DecideAddressesCalled(WebhookNotificationConfiguration configuration, Microsoft.Extensions.Logging.ILogger logger)
        => HttpAddressCalled(configuration.Name, configuration.Url, logger);
}
