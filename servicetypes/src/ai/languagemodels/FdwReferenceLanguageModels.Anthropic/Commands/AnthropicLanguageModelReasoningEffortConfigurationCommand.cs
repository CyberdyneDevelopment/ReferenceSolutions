using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Services.Configuration;

namespace FdwReferenceLanguageModels.Anthropic.Commands;

/// <summary>Reads and writes <c>agent.AnthropicLanguageModelConfigurationReasoningEffort</c> rows as <see cref="AnthropicLanguageModelReasoningEffortConfiguration"/>.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationCommands), "AnthropicLanguageModelConfigurationReasoningEffort")]
public sealed class AnthropicLanguageModelReasoningEffortConfigurationCommand : ConfigurationCommandBase<AnthropicLanguageModelReasoningEffortConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelReasoningEffortConfigurationCommand"/> class.</summary>
    public AnthropicLanguageModelReasoningEffortConfigurationCommand() : base("AnthropicLanguageModelConfigurationReasoningEffort") { }
}
