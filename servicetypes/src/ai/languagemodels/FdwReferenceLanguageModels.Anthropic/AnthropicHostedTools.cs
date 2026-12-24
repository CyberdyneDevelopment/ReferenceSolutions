using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Anthropic.Models.Messages;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>Reads what the tools Anthropic runs itself did and found: the search it ran, the results it got and the sources they give.</summary>
internal static class AnthropicHostedTools
{
    public static HostedToolActivity Started(string query)
        => new(HostedToolKinds.ByName("WebSearch"), $"searched the web for: {query}", null);

    public static HostedToolActivity Found(IReadOnlyList<LanguageModelSource> results)
        => new(HostedToolKinds.ByName("WebSearch"), "web search results", string.Join("; ", results.Select(result => $"{result.Title} ({result.Address})")));

    public static string Query(IReadOnlyDictionary<string, JsonElement> input)
        => input.TryGetValue("query", out var query) ? query.GetString() ?? string.Empty : string.Empty;

    public static IReadOnlyList<LanguageModelSource> Results(WebSearchToolResultBlock block)
        => block.Content.TryPickWebSearchResultBlocks(out var results)
            ? [.. results.Select(result => new LanguageModelSource(result.Title, result.Url, null))]
            : [];
}
