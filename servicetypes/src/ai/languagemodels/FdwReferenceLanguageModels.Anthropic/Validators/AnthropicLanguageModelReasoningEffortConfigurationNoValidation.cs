using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Validation.Configuration;

namespace FdwReferenceLanguageModels.Anthropic.Validators;

/// <summary>
/// States that <see cref="AnthropicLanguageModelReasoningEffortConfiguration"/> has no validator of its own: its owner's validator, which checks every name
/// against the collection it comes from, covers it.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationValidators), "AnthropicLanguageModelReasoningEffortConfiguration")]
public sealed class AnthropicLanguageModelReasoningEffortConfigurationNoValidation : UnvalidatedConfiguration<AnthropicLanguageModelReasoningEffortConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelReasoningEffortConfigurationNoValidation"/> class.</summary>
    public AnthropicLanguageModelReasoningEffortConfigurationNoValidation()
        : base("AnthropicLanguageModelReasoningEffortConfiguration", "The owning language model row is validated by LanguageModelConfigurationValidator, which checks each name against its collection; a child row alone has nothing more to check.")
    {
    }
}
