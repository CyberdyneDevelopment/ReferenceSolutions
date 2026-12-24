using Anthropic.Models.Messages;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>What the Anthropic request carries for one reasoning effort: the thinking setting and, when there is one, the effort level.</summary>
internal sealed class AnthropicThinkingSetting
{
    public AnthropicThinkingSetting(ThinkingConfigParam thinking, Effort? effort)
    {
        Thinking = thinking;
        Effort = effort;
    }

    public ThinkingConfigParam Thinking { get; }

    public Effort? Effort { get; }
}
