using Fdw.Services.Abstractions;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Registration;

/// <summary>Supplies the Anthropic implementation's own configuration.</summary>
public interface IAnthropicLanguageModelConfigurationProvider
    : IImplementationConfigurationProvider<ILanguageModelImplementationConfiguration>
{
}
