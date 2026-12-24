using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Validation.Configuration;

namespace FdwReferenceLanguageModels.Anthropic.Validators;

/// <summary>
/// States that <see cref="AnthropicLanguageModelCapabilityConfiguration"/> has no validator of its own: its owner's validator, which checks every name
/// against the collection it comes from, covers it.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationValidators), "AnthropicLanguageModelCapabilityConfiguration")]
public sealed class AnthropicLanguageModelCapabilityConfigurationNoValidation : UnvalidatedConfiguration<AnthropicLanguageModelCapabilityConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelCapabilityConfigurationNoValidation"/> class.</summary>
    public AnthropicLanguageModelCapabilityConfigurationNoValidation()
        : base("AnthropicLanguageModelCapabilityConfiguration", "The owning language model row is validated by LanguageModelConfigurationValidator, which checks each name against its collection; a child row alone has nothing more to check.")
    {
    }
}
