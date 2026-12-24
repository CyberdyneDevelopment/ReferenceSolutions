using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Services.Configuration;

namespace FdwReferenceLanguageModels.Anthropic.Commands;

/// <summary>Reads and writes <c>agent.AnthropicLanguageModelConfigurationCapability</c> rows as <see cref="AnthropicLanguageModelCapabilityConfiguration"/>.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationCommands), "AnthropicLanguageModelConfigurationCapability")]
public sealed class AnthropicLanguageModelCapabilityConfigurationCommand : ConfigurationCommandBase<AnthropicLanguageModelCapabilityConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelCapabilityConfigurationCommand"/> class.</summary>
    public AnthropicLanguageModelCapabilityConfigurationCommand() : base("AnthropicLanguageModelConfigurationCapability") { }
}
