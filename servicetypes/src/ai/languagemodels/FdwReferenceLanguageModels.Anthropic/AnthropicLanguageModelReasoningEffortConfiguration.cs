using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Configuration;
using Fdw.Data;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// One reasoning effort the model takes: the name of an option of <c>ReasoningEfforts</c>. Rows live in <c>agent.AnthropicLanguageModelConfigurationReasoningEffort</c>.
/// </summary>
[ExcludeFromCodeCoverage]
[GenerateMapper]
public sealed partial class AnthropicLanguageModelReasoningEffortConfiguration : IGenericConfiguration
{
    /// <inheritdoc/>
    /// <remarks>The table has no Id of its own; a row is identified by its owner and its name.</remarks>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the name of the option the row states.</summary>
    public string Name { get; set; } = string.Empty;
}
