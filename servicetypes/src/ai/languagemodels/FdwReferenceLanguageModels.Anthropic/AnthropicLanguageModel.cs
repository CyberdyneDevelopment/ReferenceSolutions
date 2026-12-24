using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Fdw.Results;
using Fdw.Services.LanguageModels;
using Fdw.Services.LanguageModels.Abstractions;
using FdwReferenceLanguageModels.Anthropic.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>
/// A language model served by Anthropic. It states how a call is made; whether a request may be made at all is decided before this, by the rule in
/// <see cref="LanguageModelBase"/>, against what the model's row says it carries.
/// </summary>
/// <remarks>Every Anthropic type is in a member of this class that nothing outside it can reach.</remarks>
public sealed class AnthropicLanguageModel : LanguageModelBase
{
    private readonly AnthropicClientSource _clients;
    private readonly AnthropicRequestMapper _requests;
    private readonly AnthropicReplyMapper _replies;
    private readonly ILogger _logger;

    internal AnthropicLanguageModel(AnthropicLanguageModelConfiguration configuration, AnthropicClientSource clients, ILogger logger)
        : base(configuration, logger)
    {
        _clients = clients;
        _logger = logger;
        _requests = new AnthropicRequestMapper(configuration.Name, logger);
        _replies = new AnthropicReplyMapper(configuration.Name, logger);
    }

    /// <inheritdoc />
    protected override async Task<IGenericResult<LanguageModelReply>> ReplyCore(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        var client = await _clients.Open(Configuration, cancellationToken).ConfigureAwait(false);
        if (!client.IsSuccess)
            return client.ToNewResult<LanguageModelReply>();

        using var vendor = client.Value!;
        var parameters = _requests.Map(request, Configuration.ModelId!);
        if (!parameters.IsSuccess)
            return parameters.ToNewResult<LanguageModelReply>();

        AnthropicLanguageModelLog.RequestSent(_logger, Name, Configuration.ModelId!, false);
        try
        {
            var message = await vendor.Messages.Create(parameters.Value!, cancellationToken).ConfigureAwait(false);
            return _replies.Map(message);
        }
        catch (AnthropicException exception)
        {
            return AnthropicFailureMapper.ToFailure<LanguageModelReply>(exception, Name, _logger);
        }
    }

    /// <inheritdoc />
    protected override async IAsyncEnumerable<LanguageModelStreamEvent> StreamCore(
        LanguageModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var client = await _clients.Open(Configuration, cancellationToken).ConfigureAwait(false);
        if (!client.IsSuccess)
        {
            yield return new FailedEvent(client);
            yield break;
        }

        using var vendor = client.Value!;
        var parameters = _requests.Map(request, Configuration.ModelId!);
        if (!parameters.IsSuccess)
        {
            yield return new FailedEvent(parameters);
            yield break;
        }

        AnthropicLanguageModelLog.RequestSent(_logger, Name, Configuration.ModelId!, true);
        var mapper = new AnthropicStreamMapper(Name, _logger);
        await using var events = vendor.Messages.CreateStreaming(parameters.Value!, cancellationToken).GetAsyncEnumerator(cancellationToken);
        while (true)
        {
            var next = await Next(events).ConfigureAwait(false);
            if (next.Failure is not null)
            {
                yield return new FailedEvent(next.Failure);
                yield break;
            }

            if (next.Event is null)
                yield break;

            foreach (var mapped in mapper.Handle(next.Event))
            {
                yield return mapped;
                if (mapped.Kind.EndsStream)
                    yield break;
            }
        }
    }

    private async Task<(RawMessageStreamEvent? Event, IGenericResult? Failure)> Next(IAsyncEnumerator<RawMessageStreamEvent> events)
    {
        try
        {
            return await events.MoveNextAsync().ConfigureAwait(false) ? (events.Current, null) : (null, null);
        }
        catch (AnthropicException exception)
        {
            return (null, AnthropicFailureMapper.ToFailure(exception, Name, _logger));
        }
    }
}
