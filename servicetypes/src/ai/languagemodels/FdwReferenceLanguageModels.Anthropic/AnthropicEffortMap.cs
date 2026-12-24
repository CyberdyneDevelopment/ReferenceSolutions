using System;
using System.Collections.Generic;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps FDW's reasoning efforts to the Anthropic request: adaptive thinking with an effort level. The current models reject a token budget, so
/// none is sent. <c>None</c> is thinking disabled, which only a model that can run without thinking accepts: which efforts a model takes is data on its
/// row, so a row for a model that cannot disable thinking does not list <c>None</c> and the request is refused before it reaches this map.
/// </summary>
internal static class AnthropicEffortMap
{
    private static readonly Dictionary<string, AnthropicThinkingSetting> Settings = new Dictionary<string, AnthropicThinkingSetting>(StringComparer.OrdinalIgnoreCase)
    {
        ["None"] = new(new ThinkingConfigDisabled(), null),
        ["Low"] = new(new ThinkingConfigAdaptive { Display = Display.Summarized }, Effort.Low),
        ["Medium"] = new(new ThinkingConfigAdaptive { Display = Display.Summarized }, Effort.Medium),
        ["High"] = new(new ThinkingConfigAdaptive { Display = Display.Summarized }, Effort.High),
        ["ExtraHigh"] = new(new ThinkingConfigAdaptive { Display = Display.Summarized }, Effort.Xhigh),
    };

    public static IGenericResult<AnthropicThinkingSetting> For(IReasoningEffort effort, string modelName, ILogger logger)
        => Settings.TryGetValue(effort.Name, out var setting)
            ? GenericResult<AnthropicThinkingSetting>.Success(setting)
            : GenericResult<AnthropicThinkingSetting>.Failure(AnthropicLanguageModelLog.EffortNotMapped(logger, modelName, effort.Name));
}
