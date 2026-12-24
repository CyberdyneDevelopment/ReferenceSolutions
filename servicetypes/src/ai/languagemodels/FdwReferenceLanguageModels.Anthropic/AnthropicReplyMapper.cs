using System.Text.Json;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>Maps a whole Anthropic reply to an FDW reply: the parts, the reasoning text, what the hosted tools did, the sources, why it stopped and what it used.</summary>
internal sealed class AnthropicReplyMapper
{
    private readonly string _modelName;
    private readonly ILogger _logger;

    public AnthropicReplyMapper(string modelName, ILogger logger)
    {
        _modelName = modelName;
        _logger = logger;
    }

    public IGenericResult<LanguageModelReply> Map(Message message)
    {
        var finishReason = AnthropicStopReasonMap.For(message.StopReason, _modelName, _logger);
        if (!finishReason.IsSuccess)
            return finishReason.ToNewResult<LanguageModelReply>();

        var collector = new AnthropicReplyCollector();
        foreach (var block in message.Content)
        {
            var added = Add(collector, block);
            if (!added.IsSuccess)
                return added.ToNewResult<LanguageModelReply>();
        }

        return GenericResult<LanguageModelReply>.Success(collector.ToReply(finishReason.Value!, AnthropicUsage.From(message.Usage)));
    }

    private IGenericResult Add(AnthropicReplyCollector collector, ContentBlock block)
    {
        if (block.TryPickText(out var text))
            return Added(() =>
            {
                collector.Parts.Add(new TextPart(text.Text));
                collector.Sources.AddRange(AnthropicCitations.From(text.Citations));
            });

        if (block.TryPickThinking(out var thinking))
            return Added(() => collector.AddReasoning(thinking.Thinking));

        if (block.TryPickToolUse(out var toolUse))
            return Added(() => collector.Parts.Add(new ToolCallPart(toolUse.ID, toolUse.Name, JsonSerializer.Serialize(toolUse.Input))));

        if (block.TryPickServerToolUse(out var serverToolUse))
            return Added(() => collector.Activities.Add(AnthropicHostedTools.Started(AnthropicHostedTools.Query(serverToolUse.Input))));

        if (block.TryPickWebSearchToolResult(out var searchResult))
            return Added(() => AddSearchResult(collector, searchResult));

        return GenericResult.Failure(AnthropicLanguageModelLog.ContentBlockNotCarried(_logger, _modelName, block.Value?.GetType().Name ?? string.Empty));
    }

    private static void AddSearchResult(AnthropicReplyCollector collector, WebSearchToolResultBlock block)
    {
        var results = AnthropicHostedTools.Results(block);
        collector.Activities.Add(AnthropicHostedTools.Found(results));
        collector.Sources.AddRange(results);
    }

    private static IGenericResult Added(System.Action add)
    {
        add();
        return GenericResult.Success();
    }
}
