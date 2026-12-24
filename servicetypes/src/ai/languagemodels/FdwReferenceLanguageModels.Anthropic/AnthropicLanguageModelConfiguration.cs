using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Configuration;
using Fdw.Data;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// The Anthropic implementation of a language model: one row of <c>agent.AnthropicLanguageModelConfiguration</c> beside its domain row in <c>agent.LanguageModel</c>.
/// </summary>
/// <remarks>
/// Every value is on the row. The model id is required and the row is refused without it; the secret manager and the secret name are the names the key is
/// asked for by, never the key. What the model carries (its capabilities and the reasoning efforts it takes) is child rows, so a new model is a new row.
/// </remarks>
[ExcludeFromCodeCoverage]
[GenerateMapper]
[ManagedConfiguration(ServiceCategory = "LanguageModel", ServiceType = "Anthropic")]
public partial class AnthropicLanguageModelConfiguration : ILanguageModelImplementationConfiguration
{
    /// <summary>Gets or sets the domain this implementation belongs to.</summary>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Domain { get; set; } = string.Empty;

    /// <inheritdoc/>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Implementation { get; set; } = string.Empty;

    /// <inheritdoc/>
    /// <remarks>Stamped by the provider from the domain row.</remarks>
    public Guid Id { get; set; }

    /// <inheritdoc/>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this is the current (active) version.</summary>
    public bool IsCurrent { get; set; }

    /// <summary>Gets or sets whether this row has been soft-deleted.</summary>
    public bool IsDeleted { get; set; }

    /// <inheritdoc/>
    public string? ModelId { get; set; }

    /// <inheritdoc/>
    public string? SecretManagerName { get; set; }

    /// <inheritdoc/>
    public string? ApiKeySecretName { get; set; }

    /// <summary>Gets or sets the capabilities the model carries, one row each in <c>agent.AnthropicLanguageModelConfigurationCapability</c>.</summary>
    [NotMapped]
    public IList<AnthropicLanguageModelCapabilityConfiguration> Capabilities { get; set; } = [];

    /// <summary>Gets or sets the reasoning efforts the model takes, one row each in <c>agent.AnthropicLanguageModelConfigurationReasoningEffort</c>.</summary>
    [NotMapped]
    public IList<AnthropicLanguageModelReasoningEffortConfiguration> ReasoningEfforts { get; set; } = [];

    /// <inheritdoc/>
    [NotMapped]
    public IReadOnlyCollection<string> CapabilityNames => [.. Capabilities.Select(capability => capability.Name)];

    /// <inheritdoc/>
    [NotMapped]
    public IReadOnlyCollection<string> ReasoningEffortNames => [.. ReasoningEfforts.Select(effort => effort.Name)];
}
