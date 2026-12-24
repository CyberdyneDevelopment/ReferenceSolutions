using System;
using Anthropic.Exceptions;
using Fdw.Results;
using Fdw.Services.LanguageModels.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// Maps what the Anthropic SDK throws to FDW's coded failures, by the SDK's typed exception classes and never by message text. An exception that is
/// not one of the SDK's is not mapped: it is a defect and is left to propagate.
/// </summary>
internal static class AnthropicFailureMapper
{
    public static bool Maps(Exception exception) => exception is AnthropicException;

    public static IGenericResult<T> ToFailure<T>(Exception exception, string modelName, ILogger logger)
        => GenericResult<T>.Failure(ToMessage(exception, modelName, logger));

    public static IGenericResult ToFailure(Exception exception, string modelName, ILogger logger)
        => GenericResult.Failure(ToMessage(exception, modelName, logger));

    private static Fdw.Messages.IGenericMessage ToMessage(Exception exception, string modelName, ILogger logger)
        => exception switch
        {
            AnthropicRateLimitException => LanguageModelLog.RateLimited(logger, modelName),
            AnthropicContentTooLargeException => LanguageModelLog.ContextTooLarge(logger, modelName),
            AnthropicRequestTimeoutException => LanguageModelLog.ProviderUnavailable(logger, modelName, exception.GetType().Name),
            Anthropic4xxException => LanguageModelLog.ProviderRefused(logger, modelName, exception.GetType().Name),
            _ => LanguageModelLog.ProviderUnavailable(logger, modelName, exception.GetType().Name),
        };
}
