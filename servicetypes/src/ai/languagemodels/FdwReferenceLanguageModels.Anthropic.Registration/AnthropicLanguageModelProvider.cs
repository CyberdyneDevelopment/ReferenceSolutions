using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Registration;

/// <summary>Builds the Anthropic implementation.</summary>
/// <remarks>
/// Resolves nothing, so it completes synchronously. The provider contract is asynchronous because resolving may be; an implementation with nothing to
/// fetch has nothing to await.
/// </remarks>
public sealed class AnthropicLanguageModelProvider : ImplementationServiceProviderBase<ILanguageModel, ILanguageModelImplementationConfiguration>, IAnthropicLanguageModelProvider
{
    private readonly IAnthropicLanguageModelFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelProvider"/> class.</summary>
    /// <param name="factory">Builds the model.</param>
    public AnthropicLanguageModelProvider(IAnthropicLanguageModelFactory factory) => _factory = factory;

    /// <inheritdoc />
    public override Task<IGenericResult<ILanguageModel>> Create(
        ILanguageModelImplementationConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var created = _factory.Create(configuration);
        return Task.FromResult(created.IsSuccess && created.Value is not null
            ? GenericResult<ILanguageModel>.Success(created.Value)
            : created.ToNewResult<ILanguageModel>());
    }
}
