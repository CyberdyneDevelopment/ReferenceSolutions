using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Extensions;
using Fdw.Services.Notifications.Logging;
using Fdw.Services.Notifications.Results;
using Fdw.Services.Outbound;
using Fdw.Services.Settings;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace FdwReferenceNotifications.Email;

/// <summary>
/// Notification service for sending emails via SMTP using MailKit.
/// </summary>
public sealed class EmailNotificationService : INotificationService
{
    private readonly EmailNotificationConfiguration _configuration;
    private readonly ILogger<EmailNotificationService> _logger;
    private readonly IOutboundAddressPolicy _outboundAddresses;
    private readonly IRecipientDomainPolicy _recipientDomains;
    private readonly string _id;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailNotificationService"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="configuration">The email configuration.</param>
    /// <param name="outboundAddresses">The platform administrator's list of the addresses the host may call: the e-mail server is one (FDW-9245).</param>
    /// <param name="recipientDomains">The platform administrator's list of the recipient domains the host may send to (FDW-9245).</param>
    public EmailNotificationService(
        ILogger<EmailNotificationService> logger,
        EmailNotificationConfiguration configuration,
        IOutboundAddressPolicy outboundAddresses,
        IRecipientDomainPolicy recipientDomains)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _outboundAddresses = outboundAddresses ?? throw new ArgumentNullException(nameof(outboundAddresses));
        _recipientDomains = recipientDomains ?? throw new ArgumentNullException(nameof(recipientDomains));
        _id = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Gets the current email configuration.
    /// </summary>
    private EmailNotificationConfiguration Configuration => _configuration;

    /// <inheritdoc/>
    public string Id => _id;

    /// <inheritdoc/>
    public string ServiceType => "Notification";

    /// <inheritdoc/>
    public string Name => _configuration.Name;

    /// <inheritdoc/>
    public bool IsAvailable => true;

    /// <inheritdoc/>
    public INotificationChannel Channel => NotificationChannels.ByName("Email");

    /// <inheritdoc/>
    public IGenericResult Validate(INotificationRequest request)
    {
        if (request.Recipients.Count == 0)
        {
            return GenericResult.Failure(NotificationResultCodes.ByName("NoRecipients"), _logger);
        }

        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return GenericResult.Failure(NotificationResultCodes.ByName("EmptyMessage"), _logger);
        }

        // Validate email addresses
        foreach (var recipient in request.Recipients)
        {
            if (!IsValidEmail(recipient))
            {
                return GenericResult.Failure(
                    NotificationResultCodes.ByName("InvalidEmailAddress"),
                    _logger,
                    ResultDetails.Create().With("EmailAddress", recipient));
            }
        }

        return GenericResult.Success();
    }

    /// <inheritdoc/>
    public async Task<IGenericResult<INotificationResult>> Send(
        INotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        // The host connects only to an e-mail server, and sends only to recipients, the platform administrator allows; a channel stored before the
        // check is refused here with the coded failure, and nothing is opened (FDW-9245).
        var admitted = await Admit(request, cancellationToken).ConfigureAwait(false);
        if (admitted.IsFailure)
        {
            return admitted.ToNewResult<INotificationResult>();
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(Configuration.FromName ?? string.Empty, Configuration.FromAddress));

            foreach (var recipient in request.Recipients)
            {
                message.To.Add(MailboxAddress.Parse(recipient));
            }

            if (!string.IsNullOrEmpty(Configuration.ReplyToAddress))
            {
                message.ReplyTo.Add(MailboxAddress.Parse(Configuration.ReplyToAddress));
            }

            message.Subject = request.Subject;

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = request.Message,
                TextBody = request.Message.StripHtmlTags()
            };

            message.Body = bodyBuilder.ToMessageBody();

            // Set priority header
            if (string.Equals(request.Priority.Name, "High", StringComparison.Ordinal) || string.Equals(request.Priority.Name, "Critical", StringComparison.Ordinal))
            {
                message.Importance = MessageImportance.High;
            }

            NotificationLogger.ConnectingToSmtp(_logger, Configuration.SmtpHost, Configuration.SmtpPort);

            using var client = new SmtpClient();

            var secureSocketOptions = Configuration.UseSsl
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.None;

            await client.ConnectAsync(
                Configuration.SmtpHost,
                Configuration.SmtpPort,
                secureSocketOptions,
                cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(Configuration.Username)
                && !string.IsNullOrEmpty(Configuration.Password))
            {
                NotificationLogger.SmtpAuthenticating(_logger);
                await client.AuthenticateAsync(
                    Configuration.Username,
                    Configuration.Password,
                    cancellationToken).ConfigureAwait(false);
            }

            var response = await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);

            NotificationLogger.EmailSent(_logger, request.Recipients.Count);

            return GenericResult<INotificationResult>.Success(
                NotificationResult.Success(request.RequestId, response.ResponseText));
        }
        catch (Exception ex)
        {
            return GenericResult<INotificationResult>.Failure(
                NotificationLogger.EmailSendFailed(_logger, ex, ex.Message));
        }
    }

    // The e-mail server is judged as the address smtp://host:port by the list of allowed addresses, each recipient by its domain (FDW-9245).
    private async Task<IGenericResult> Admit(INotificationRequest request, CancellationToken cancellationToken)
    {
        var server = SmtpAddresses.Of(Configuration.SmtpHost, Configuration.SmtpPort, _logger);
        if (server.IsFailure)
        {
            return server;
        }

        var reachable = await _outboundAddresses.Check(server.Value!, cancellationToken).ConfigureAwait(false);
        if (reachable.IsFailure)
        {
            return reachable;
        }

        foreach (var recipient in request.Recipients)
        {
            var allowed = await _recipientDomains.Check(recipient, cancellationToken).ConfigureAwait(false);
            if (allowed.IsFailure)
            {
                return allowed;
            }
        }

        return GenericResult.Success();
    }

    /// <inheritdoc/>
    public async Task<IGenericResult<T>> Execute<T>(IGenericCommand command, CancellationToken cancellationToken = default)
    {
        if (command is not INotificationRequest request)
        {
            return GenericResult<T>.Failure(
                NotificationResultCodes.ByName("UnsupportedCommand"),
                _logger,
                ResultDetails.Create().With("CommandType", command.GetType().Name));
        }

        var result = await Send(request, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return GenericResult<T>.Chain(
                NotificationResultCodes.ByName("SendFailed"),
                result,
                _logger,
                ResultDetails.Create().With("Message", result.FailureReason().Message));
        }

        if (result.Value is T typedResult)
        {
            return GenericResult<T>.Success(typedResult);
        }

        return GenericResult<T>.Failure(
            NotificationResultCodes.ByName("UnexpectedResultType"),
            _logger,
            ResultDetails.Create().With("ExpectedType", typeof(T).Name));
    }

    /// <inheritdoc/>
    public async Task<IGenericResult> Execute(IGenericCommand command, CancellationToken cancellationToken = default)
    {
        if (command is not INotificationRequest request)
        {
            return GenericResult.Failure(
                NotificationResultCodes.ByName("UnsupportedCommand"),
                _logger,
                ResultDetails.Create().With("CommandType", command.GetType().Name));
        }

        var result = await Send(request, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? GenericResult.Success()
            : GenericResult.Chain(
                NotificationResultCodes.ByName("SendFailed"),
                result,
                _logger,
                ResultDetails.Create().With("Message", result.FailureReason().Message));
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return string.Equals(addr.Address, email, StringComparison.Ordinal);
        }
        catch (FormatException ex)
        {
            // Why: MailAddress throws FormatException for invalid email syntax — treat as invalid.
            // ex is observed (referenced below) so the exception is not silently discarded.
            _ = ex;
            return false;
        }
        catch (ArgumentException ex)
        {
            // Why: MailAddress throws ArgumentException for malformed display-name portions.
            _ = ex;
            return false;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // No unmanaged resources to dispose
    }
}
