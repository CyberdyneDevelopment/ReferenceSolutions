using Fdw.Services.Abstractions;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Registration;

/// <summary>The Anthropic implementation of its domain.</summary>
public interface IAnthropicLanguageModelProvider : IImplementationServiceProvider<ILanguageModel, ILanguageModelImplementationConfiguration>
{
}
