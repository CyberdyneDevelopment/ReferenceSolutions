using System.Collections.Generic;
using System.Linq;
using Anthropic.Models.Messages;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Reads the sources a reply cites. This provider asks for web search only, so the citations that arise are web search result locations; a citation of
/// another kind would need a document the request does not send.
/// </summary>
internal static class AnthropicCitations
{
    public static IReadOnlyList<LanguageModelSource> From(IReadOnlyList<TextCitation>? citations)
        => citations is null
            ? []
            : [.. citations.Select(Source).OfType<LanguageModelSource>()];

    public static LanguageModelSource? Source(TextCitation citation)
        => citation.TryPickCitationsWebSearchResultLocation(out var location) ? From(location) : null;

    public static LanguageModelSource? Source(Citation citation)
        => citation.TryPickCitationsWebSearchResultLocation(out var location) ? From(location) : null;

    private static LanguageModelSource From(CitationsWebSearchResultLocation location)
        => new(location.Title ?? string.Empty, location.Url, location.CitedText);
}
