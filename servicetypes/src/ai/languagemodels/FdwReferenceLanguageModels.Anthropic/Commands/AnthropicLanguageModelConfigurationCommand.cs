using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Services.Configuration;

namespace FdwReferenceLanguageModels.Anthropic.Commands;

/// <summary>Reads and writes <c>agent.AnthropicLanguageModelConfiguration</c> rows as <see cref="AnthropicLanguageModelConfiguration"/>.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationCommands), "AnthropicLanguageModelConfiguration")]
public sealed class AnthropicLanguageModelConfigurationCommand : ConfigurationCommandBase<AnthropicLanguageModelConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelConfigurationCommand"/> class.</summary>
    public AnthropicLanguageModelConfigurationCommand() : base("AnthropicLanguageModelConfiguration") { }
}
