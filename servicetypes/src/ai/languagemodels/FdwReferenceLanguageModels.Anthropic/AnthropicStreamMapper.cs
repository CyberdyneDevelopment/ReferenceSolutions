using System.Collections.Generic;
using System.Text.Json;
using Anthropic.Core;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps one Anthropic stream to FDW's stream events. It holds what a stream needs across events: the tool calls being read, the sources cited and the
/// tokens used. One mapper is made for one stream.
/// </summary>
internal sealed class AnthropicStreamMapper
{
    private readonly string _modelName;
    private readonly ILogger _logger;
    private readonly Dictionary<long, AnthropicToolAccumulator> _tools = [];
    private readonly List<LanguageModelSource> _sources = [];
    private long _inputTokens;
    private long _outputTokens;
    private ApiEnum<string, StopReason>? _stopReason;

    public AnthropicStreamMapper(string modelName, ILogger logger)
    {
        _modelName = modelName;
        _logger = logger;
    }

    public IReadOnlyList<LanguageModelStreamEvent> Handle(RawMessageStreamEvent streamEvent)
    {
        if (streamEvent.TryPickStart(out var start))
        {
            _inputTokens = start.Message.Usage.InputTokens;
            return [];
        }

        if (streamEvent.TryPickContentBlockStart(out var blockStart))
            return Started(blockStart);

        if (streamEvent.TryPickContentBlockDelta(out var blockDelta))
            return Delta(blockDelta);

        if (streamEvent.TryPickContentBlockStop(out var blockStop))
            return Stopped(blockStop.Index);

        if (streamEvent.TryPickDelta(out var messageDelta))
        {
            _stopReason = messageDelta.Delta.StopReason;
            _outputTokens = messageDelta.Usage.OutputTokens;
            return [];
        }

        return streamEvent.TryPickStop(out _) ? Finished() : [];
    }

    private IReadOnlyList<LanguageModelStreamEvent> Started(RawContentBlockStartEvent started)
    {
        var block = started.ContentBlock;
        if (block.TryPickToolUse(out var toolUse))
        {
            _tools[started.Index] = new AnthropicToolAccumulator(toolUse.ID, toolUse.Name, false);
            return [];
        }

        if (block.TryPickServerToolUse(out var serverToolUse))
        {
            _tools[started.Index] = new AnthropicToolAccumulator(serverToolUse.ID, string.Empty, true);
            return [];
        }

        return block.TryPickWebSearchToolResult(out var searchResult) ? Found(searchResult) : [];
    }

    private IReadOnlyList<LanguageModelStreamEvent> Found(WebSearchToolResultBlock block)
    {
        var results = AnthropicHostedTools.Results(block);
        _sources.AddRange(results);
        return [new HostedToolActivityEvent(AnthropicHostedTools.Found(results))];
    }

    private IReadOnlyList<LanguageModelStreamEvent> Delta(RawContentBlockDeltaEvent deltaEvent)
    {
        var delta = deltaEvent.Delta;
        if (delta.TryPickText(out var text))
            return [new TextPieceEvent(text.Text)];

        if (delta.TryPickThinking(out var thinking))
            return [new ReasoningPieceEvent(thinking.Thinking)];

        if (delta.TryPickInputJson(out var input) && _tools.TryGetValue(deltaEvent.Index, out var accumulator))
            accumulator.Append(input.PartialJson);

        if (delta.TryPickCitations(out var citations) && AnthropicCitations.Source(citations.Citation) is { } source)
            _sources.Add(source);

        return [];
    }

    private IReadOnlyList<LanguageModelStreamEvent> Stopped(long index)
    {
        if (!_tools.Remove(index, out var accumulator))
            return [];

        return accumulator.RunsInProvider
            ? [new HostedToolActivityEvent(AnthropicHostedTools.Started(Query(accumulator.Json())))]
            : [new ToolCallEvent(new ToolCallPart(accumulator.Id, accumulator.Name, accumulator.Json()))];
    }

    private IReadOnlyList<LanguageModelStreamEvent> Finished()
    {
        var finishReason = AnthropicStopReasonMap.For(_stopReason, _modelName, _logger);
        if (!finishReason.IsSuccess)
            return [new FailedEvent(finishReason)];

        var usage = new LanguageModelUsage(int.CreateSaturating(_inputTokens), int.CreateSaturating(_outputTokens));
        return [new CompletedEvent(finishReason.Value!, usage, _sources)];
    }

    private static string Query(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("query", out var query)
                ? query.GetString() ?? string.Empty
                : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }
}
