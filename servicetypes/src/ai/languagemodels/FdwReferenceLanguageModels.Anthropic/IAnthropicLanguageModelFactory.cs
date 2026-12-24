using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// The factory for the Anthropic language model.
/// </summary>
/// <remarks>
/// Its own type, so the container can tell this provider's factory from every other provider's in the domain: registering them all under the
/// domain's closed generic gave each provider the same service type, and TryAdd keeps the first.
/// </remarks>
public interface IAnthropicLanguageModelFactory : ILanguageModelFactory<ILanguageModel, AnthropicLanguageModelConfiguration>
{
}
