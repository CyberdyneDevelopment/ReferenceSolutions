using Anthropic.Models.Messages;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>Reads the tokens a call used from Anthropic's usage.</summary>
internal static class AnthropicUsage
{
    public static LanguageModelUsage From(Usage usage)
        => new(int.CreateSaturating(usage.InputTokens), int.CreateSaturating(usage.OutputTokens));
}
