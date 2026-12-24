using System.Collections.Generic;
using System.Text;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>What a reply gathers as its blocks are read: the parts, the reasoning text, what the hosted tools did and the sources cited.</summary>
internal sealed class AnthropicReplyCollector
{
    private readonly StringBuilder _reasoning = new();

    public List<LanguageModelMessagePart> Parts { get; } = [];

    public List<HostedToolActivity> Activities { get; } = [];

    public List<LanguageModelSource> Sources { get; } = [];

    public void AddReasoning(string text) => _reasoning.Append(text);

    public LanguageModelReply ToReply(IFinishReason finishReason, LanguageModelUsage usage)
        => new(Parts, _reasoning.ToString(), Activities, Sources, finishReason, usage);
}
