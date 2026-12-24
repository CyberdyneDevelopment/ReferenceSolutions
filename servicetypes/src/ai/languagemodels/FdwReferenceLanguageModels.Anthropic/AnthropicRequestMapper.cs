using System;
using System.Collections.Generic;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>Maps an FDW request to the Anthropic request: the model id, the output limit, the conversation, the tools and the thinking setting for the effort.</summary>
internal sealed class AnthropicRequestMapper
{
    private readonly string _modelName;
    private readonly ILogger _logger;
    private readonly AnthropicPartMapper _parts;
    private readonly AnthropicToolMapper _tools;
    private readonly Dictionary<string, Func<List<ContentBlockParam>, MessageParam>> _roles;

    public AnthropicRequestMapper(string modelName, ILogger logger)
    {
        _modelName = modelName;
        _logger = logger;
        _parts = new AnthropicPartMapper(modelName, logger);
        _tools = new AnthropicToolMapper(modelName, logger);
        _roles = new Dictionary<string, Func<List<ContentBlockParam>, MessageParam>>(StringComparer.OrdinalIgnoreCase)
        {
            ["User"] = blocks => new UserMessageParam { Content = blocks },
            ["Assistant"] = blocks => new AssistantMessageParam { Content = blocks },
        };
    }

    public IGenericResult<MessageCreateParams> Map(LanguageModelRequest request, string modelId)
    {
        var setting = AnthropicEffortMap.For(request.ReasoningEffort, _modelName, _logger);
        if (!setting.IsSuccess)
            return setting.ToNewResult<MessageCreateParams>();

        var messages = Messages(request.Messages);
        if (!messages.IsSuccess)
            return messages.ToNewResult<MessageCreateParams>();

        var tools = _tools.Map(request.Tools);
        if (!tools.IsSuccess)
            return tools.ToNewResult<MessageCreateParams>();

        return GenericResult<MessageCreateParams>.Success(Assemble(request, modelId, setting.Value!, messages.Value!, tools.Value!));
    }

    private static MessageCreateParams Assemble(
        LanguageModelRequest request,
        string modelId,
        AnthropicThinkingSetting setting,
        List<MessageParam> messages,
        IReadOnlyList<ToolUnion> tools)
        => new()
        {
            Model = modelId,
            MaxTokens = request.MaxOutputTokens,
            Messages = messages,
            Thinking = setting.Thinking,
            OutputConfig = setting.Effort is { } effort ? new OutputConfig { Effort = effort } : null,
            System = request.SystemInstruction is null ? null : (MessageCreateParamsSystem)request.SystemInstruction,
            Tools = tools.Count > 0 ? [.. tools] : null,
        };

    private IGenericResult<List<MessageParam>> Messages(IReadOnlyList<LanguageModelMessage> messages)
    {
        var mapped = new List<MessageParam>(messages.Count);
        foreach (var message in messages)
        {
            var one = Message(message);
            if (!one.IsSuccess)
                return one.ToNewResult<List<MessageParam>>();

            mapped.Add(one.Value!);
        }

        return GenericResult<List<MessageParam>>.Success(mapped);
    }

    private IGenericResult<MessageParam> Message(LanguageModelMessage message)
    {
        if (!_roles.TryGetValue(message.Role.Name, out var make))
            return GenericResult<MessageParam>.Failure(AnthropicLanguageModelLog.RoleNotMapped(_logger, _modelName, message.Role.Name));

        var blocks = new List<ContentBlockParam>(message.Parts.Count);
        foreach (var part in message.Parts)
        {
            var block = _parts.Map(part);
            if (!block.IsSuccess)
                return block.ToNewResult<MessageParam>();

            blocks.Add(block.Value!);
        }

        return GenericResult<MessageParam>.Success(make(blocks));
    }
}
