using Fdw.Services.Configuration;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.LanguageModels.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic.Registration;

/// <summary>Supplies the Anthropic implementation's own configuration.</summary>
public sealed class AnthropicLanguageModelConfigurationProvider
    : ImplementationProviderBase<AnthropicLanguageModelConfiguration, ILanguageModelImplementationConfiguration>,
      IAnthropicLanguageModelConfigurationProvider
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelConfigurationProvider"/> class.</summary>
    /// <param name="logger">Logger for this provider instance.</param>
    /// <param name="gatewayProvider">Supplies the gateway onto the configuration store.</param>
    /// <param name="dataStoreName">The store this provider's rows live in -- passed by its registration.</param>
    /// <param name="pathName">The schema its rows live in -- passed by its registration.</param>
    /// <param name="containerName">The container its rows live in -- passed by its registration.</param>
    public AnthropicLanguageModelConfigurationProvider(
        ILogger<AnthropicLanguageModelConfigurationProvider> logger,
        IConfigurationGatewayProvider gatewayProvider,
        string dataStoreName,
        string pathName,
        string containerName)
        : base(logger, gatewayProvider, dataStoreName, pathName, containerName)
    {
    }
}
