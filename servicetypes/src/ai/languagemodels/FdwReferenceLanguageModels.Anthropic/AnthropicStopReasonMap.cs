using System.Collections.Generic;
using Anthropic.Core;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using Fdw.Services.LanguageModels.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps the reason Anthropic stopped to one of FDW's finish reasons. A stop reason FDW has no finish reason for (a paused turn, which only comes with
/// server tools this provider does not ask to pause) is a coded failure, not a guess.
/// </summary>
internal static class AnthropicStopReasonMap
{
    private static readonly Dictionary<StopReason, string> FinishReasonNames = new Dictionary<StopReason, string>
    {
        [StopReason.EndTurn] = "Completed",
        [StopReason.StopSequence] = "Completed",
        [StopReason.MaxTokens] = "Length",
        [StopReason.ModelContextWindowExceeded] = "Length",
        [StopReason.Refusal] = "ContentFilter",
        [StopReason.ToolUse] = "ToolCalls",
    };

    public static IGenericResult<IFinishReason> For(ApiEnum<string, StopReason>? stopReason, string modelName, ILogger logger)
    {
        if (stopReason is null)
            return GenericResult<IFinishReason>.Failure(LanguageModelLog.ProviderStopNotMapped(logger, modelName, string.Empty));

        var stop = stopReason.Value();
        return FinishReasonNames.TryGetValue(stop, out var name)
            ? GenericResult<IFinishReason>.Success(FinishReasons.ByName(name))
            : GenericResult<IFinishReason>.Failure(LanguageModelLog.ProviderStopNotMapped(logger, modelName, stop.ToString()));
    }
}
