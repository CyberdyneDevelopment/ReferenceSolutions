using System;
using System.Net.Http;
using Fdw.Results;
using Fdw.Services;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.LanguageModels.Abstractions;
using Fdw.Services.LanguageModels.Logging;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>Builds <see cref="AnthropicLanguageModel"/> instances from their configuration rows.</summary>
/// <remarks>A missing configuration is a failed result: nothing is assumed in its place.</remarks>
public sealed class AnthropicLanguageModelFactory
    : ServiceFactoryBase<ILanguageModel, AnthropicLanguageModelConfiguration>, IAnthropicLanguageModelFactory
{
    private readonly AnthropicClientSource _clients;
    private readonly ILoggerFactory? _loggerFactory;

    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelFactory"/> class.</summary>
    /// <param name="secrets">Resolves the secret manager that holds the key.</param>
    /// <param name="authenticationContext">Sets the system context the key is read in.</param>
    /// <param name="loggerFactory">Makes the loggers of the models it builds.</param>
    public AnthropicLanguageModelFactory(
        ISecretManagerProvider secrets,
        IAuthenticationContextAccessor authenticationContext,
        ILoggerFactory? loggerFactory = null)
        : this(secrets, authenticationContext, null, loggerFactory)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AnthropicLanguageModelFactory"/> class that makes each call over an HTTP client the caller supplies.</summary>
    /// <param name="secrets">Resolves the secret manager that holds the key.</param>
    /// <param name="authenticationContext">Sets the system context the key is read in.</param>
    /// <param name="httpClientSource">Supplies the HTTP client a call is made over, for a caller that controls the transport, such as a test with a fake handler.</param>
    /// <param name="loggerFactory">Makes the loggers of the models it builds.</param>
    public AnthropicLanguageModelFactory(
        ISecretManagerProvider secrets,
        IAuthenticationContextAccessor authenticationContext,
        Func<HttpClient>? httpClientSource,
        ILoggerFactory? loggerFactory)
    {
        _loggerFactory = loggerFactory;
        _clients = new AnthropicClientSource(secrets, authenticationContext, httpClientSource, loggerFactory?.CreateLogger<AnthropicClientSource>());
    }

    /// <inheritdoc />
    public override IGenericResult<ILanguageModel> Create(AnthropicLanguageModelConfiguration configuration)
    {
        var logger = _loggerFactory?.CreateLogger<AnthropicLanguageModel>() ?? NullLogger<AnthropicLanguageModel>.Instance;
        return configuration is null
            ? GenericResult<ILanguageModel>.Failure(LanguageModelLog.ModelNotConfigured(logger, nameof(configuration)))
            : GenericResult<ILanguageModel>.Success(new AnthropicLanguageModel(configuration, _clients, logger));
    }
}
