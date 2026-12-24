using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.SecretManagers.Abstractions.Handlers;
using Fdw.Services.SecretManagers.Abstractions.Results;
using Fdw.Services.SecretManagers.Commands;
using FdwReferenceSecretManagers.EnvironmentVariable.Logging;
using Fdw.Services.SecretManagers.Handlers;
using FdwReferenceSecretManagers.EnvironmentVariable.Configuration;
using Fdw.Services.SecretManagers;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.EnvironmentVariable.Handlers;

/// <summary>
/// Handler for GetSecret commands against environment variables.
/// </summary>
[TypeOption(typeof(EnvironmentVariableCommandHandlers), "GetSecret")]
[ExcludeFromCodeCoverage(Justification = "TypeOption handler - integration tested")]
public sealed class EnvironmentVariableGetSecretHandler
    : SecretManagerCommandHandlerBase<GetSecretManagerCommand, SecretValue>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EnvironmentVariableGetSecretHandler"/> class.
    /// </summary>
    public EnvironmentVariableGetSecretHandler()
        : base(name: "GetSecret")
    {
    }

    /// <inheritdoc />
    protected override Task<IGenericResult<SecretValue>> Execute(
        GetSecretManagerCommand command,
        ISecretManagerExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (context is not EnvironmentVariableExecutionContext envContext)
        {
            return Task.FromResult(GenericResult<SecretValue>.Failure(
                SecretManagerResultCodes.ByName("InvalidExecutionContext"),
                context.Logger,
                ResultDetails.Create().With("ExpectedType", nameof(EnvironmentVariableExecutionContext))));
        }

        if (string.IsNullOrWhiteSpace(command.SecretKey))
        {
            return Task.FromResult(GenericResult<SecretValue>.Failure(
                EnvironmentVariableLogger.SecretKeyRequired(envContext.Logger, "GetSecret")));
        }

        var config = envContext.EnvironmentVariableConfiguration;
        var variableName = GetEnvironmentVariableName(command.SecretKey, config);
        EnvironmentVariableLogger.TraceSecretKeyLookup(envContext.Logger, command.SecretKey, variableName);
        var target = config.IdentifyTarget();
        if (target.IsFailure || target.Value is not { } option)
        {
            return Task.FromResult(target.ToNewResult<SecretValue>());
        }

        var value = Environment.GetEnvironmentVariable(variableName, option.SystemTarget);

        if (value == null)
        {
            return Task.FromResult(GenericResult<SecretValue>.Failure(
                EnvironmentVariableLogger.EnvironmentVariableNotFound(envContext.Logger, variableName)));
        }

        EnvironmentVariableLogger.SecretRetrieved(envContext.Logger, variableName);

        var secretValue = new SecretValue(
            key: config.StripPrefix ? command.SecretKey : variableName,
            value: value,
            version: null,
            createdAt: null,
            modifiedAt: null,
            expiresAt: null,
            metadata: new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["EnvironmentVariableName"] = variableName,
                ["Target"] = config.Target
            });

        return Task.FromResult(GenericResult<SecretValue>.Success(secretValue));
    }

    /// <inheritdoc />
    protected override IGenericResult ValidateTypedCommand(GetSecretManagerCommand command, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(command.SecretKey))
        {
            return GenericResult.Failure(
                SecretManagerResultCodes.ByName("SecretKeyRequired"),
                logger,
                ResultDetails.Create().With("Operation", "GetSecret"));
        }

        return GenericResult.Success();
    }

    private static string GetEnvironmentVariableName(string secretKey, EnvironmentVariableConfiguration config)
    {
        if (!string.IsNullOrEmpty(config.Prefix) && config.StripPrefix)
        {
            return config.Prefix + secretKey;
        }

        return secretKey;
    }
}
