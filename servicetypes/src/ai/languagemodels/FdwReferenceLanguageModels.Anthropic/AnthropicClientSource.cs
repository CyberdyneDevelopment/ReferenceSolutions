using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Anthropic;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.LanguageModels.Abstractions;
using Fdw.Services.LanguageModels.Logging;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Opens an Anthropic client for one call. The key is read from the secret manager the row names, under the secret name the row states, each time a
/// client is opened, and goes no further than the client: it is in no log line, no message and no field.
/// </summary>
internal sealed class AnthropicClientSource
{
    private readonly ISecretManagerProvider _secrets;
    private readonly IAuthenticationContextAccessor _authenticationContext;
    private readonly Func<HttpClient>? _httpClientSource;
    private readonly ILogger _logger;

    public AnthropicClientSource(
        ISecretManagerProvider secrets,
        IAuthenticationContextAccessor authenticationContext,
        Func<HttpClient>? httpClientSource,
        ILogger? logger)
    {
        _secrets = secrets;
        _authenticationContext = authenticationContext;
        _httpClientSource = httpClientSource;
        _logger = logger ?? NullLogger.Instance;
    }

    public async Task<IGenericResult<IAnthropicClient>> Open(ILanguageModelImplementationConfiguration configuration, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.SecretManagerName) || string.IsNullOrWhiteSpace(configuration.ApiKeySecretName))
            return GenericResult<IAnthropicClient>.Failure(LanguageModelLog.ModelNotConfigured(_logger, configuration.Name));

        var key = await ReadKey(configuration, configuration.SecretManagerName!, configuration.ApiKeySecretName!, cancellationToken).ConfigureAwait(false);
        if (!key.IsSuccess)
            return key.ToNewResult<IAnthropicClient>();

        AnthropicLanguageModelLog.ClientOpened(_logger, configuration.Name);
        return GenericResult<IAnthropicClient>.Success(Build(key.Value!));
    }

    private AnthropicClient Build(string key)
        => _httpClientSource is null
            ? new AnthropicClient { ApiKey = key }
            : new AnthropicClient { ApiKey = key, HttpClient = _httpClientSource() };

    private async Task<IGenericResult<string>> ReadKey(
        ILanguageModelImplementationConfiguration configuration,
        string secretManagerName,
        string secretName,
        CancellationToken cancellationToken)
    {
        // A platform secret, like the token signing key: read in the system context, not the caller's, so what the caller may see does not decide whether a model can answer.
        using var systemScope = new SystemAuthenticationContextScope(_authenticationContext);

        var manager = await _secrets.Get(secretManagerName, cancellationToken).ConfigureAwait(false);
        if (!manager.IsSuccess)
            return manager.ToNewResult<string>();

        var secret = await manager.Value!
            .Execute<SecretValue>(new GetSecretManagerCommand(container: null, secretKey: secretName), cancellationToken)
            .ConfigureAwait(false);
        // Why Caused: a failed secret read carries its own code and messages, which pass up under this message (FDW-8538).
        if (!secret.IsSuccess)
            return GenericResult.Caused(secret, LanguageModelLog.SecretNotFound(_logger, configuration.Name, secretManagerName, secretName))
                .ToNewResult<string>();

        using var value = secret.Value!;
        var text = value.AccessStringValue(plain => plain);
        return string.IsNullOrWhiteSpace(text)
            ? GenericResult<string>.Failure(AnthropicLanguageModelLog.ApiKeyEmpty(_logger, configuration.Name, secretName))
            : GenericResult<string>.Success(text);
    }
}
