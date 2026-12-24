using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Results;
using Fdw.ServiceTypes.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.LanguageModels;
using Fdw.Services.LanguageModels.Abstractions;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FdwReferenceLanguageModels.Anthropic.Registration;

/// <summary>
/// The Anthropic provider's option of the language model domain: its factory, its providers and its configuration provider.
/// </summary>
/// <remarks>
/// A cross-assembly option of <see cref="LanguageModelTypes"/>. The entry-point app's Registration.SourceGenerators module initializer registers it when
/// this package is referenced -- package reference IS the registration intent -- and the app's <c>LanguageModelTypes.Configure/Register/Initialize</c>
/// calls run the phases below. No app-side registration code exists for it.
/// </remarks>
[ExcludeFromCodeCoverage]
[Implementation(typeof(LanguageModelTypes), "Anthropic")]
public sealed class AnthropicLanguageModelType
    : LanguageModelTypeBase<ILanguageModel, IAnthropicLanguageModelFactory, AnthropicLanguageModelConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelType"/> class.</summary>
    public AnthropicLanguageModelType() : base(
        name: "Anthropic",
        sectionName: "Anthropic",
        displayName: "Anthropic",
        description: "Claude language models served by Anthropic",
        defaultContainerName: "AnthropicLanguageModelConfiguration")
    {
        Registration((builder, loggerFactory) =>
        {
            // Scoped, like the credential service's factory: it holds the scoped secret manager provider, and a singleton holding a scoped dependency is the
            // captive-lifetime bug.
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IAnthropicLanguageModelFactory),
                sp => new AnthropicLanguageModelFactory(
                    sp.GetRequiredService<ISecretManagerProvider>(),
                    sp.GetRequiredService<IAuthenticationContextAccessor>(),
                    sp.GetService<ILoggerFactory>()),
                ServiceLifetime.Scoped));
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IAnthropicLanguageModelProvider),
                sp => new AnthropicLanguageModelProvider(sp.GetRequiredService<IAnthropicLanguageModelFactory>()),
                ServiceLifetime.Scoped));
            builder.Services.AddSingleton<IAnthropicLanguageModelConfigurationProvider, AnthropicLanguageModelConfigurationProvider>(sp => new AnthropicLanguageModelConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<AnthropicLanguageModelConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                LanguageModelTypes.ConfigurationConnection, PathName, Container));

            // Decorate the domain's own scoped registration of the provider -- already in builder.Services by the time this runs, since the collection's own
            // Registration body sets it up before it runs the options.
            var existing = builder.Services.Single(descriptor => descriptor.ServiceType == typeof(ILanguageModelProvider));
            builder.Services.Remove(existing);
            builder.Services.AddScoped<ILanguageModelProvider>(sp =>
            {
                var provider = (ILanguageModelProvider)existing.ImplementationFactory!(sp);
                var registered = provider.Register(Name, () => sp.GetRequiredService<IAnthropicLanguageModelProvider>());
                if (!registered.IsSuccess)
                {
                    ServiceTypeLog.OptionFactoryRegistrationFailed(
                        sp.GetService<ILoggerFactory>()?.CreateLogger<AnthropicLanguageModelType>() ?? NullLogger<AnthropicLanguageModelType>.Instance,
                        nameof(AnthropicLanguageModelType), Name, nameof(IAnthropicLanguageModelProvider), registered.CurrentMessage);
                }

                return provider;
            });
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        // The domain's configuration provider is a singleton, so this phase reaches the same instance every later resolution sees.
        Initialization((host, loggerFactory) =>
        {
            var services = host.Services;
            services.GetRequiredService<ILanguageModelConfigurationProvider>()
                .Register(Name, services.GetRequiredService<IAnthropicLanguageModelConfigurationProvider>());
            return GenericResult<IHost>.Success(host);
        });
    }
}
