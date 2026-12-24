using System;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Outbound;
using FdwReferenceNotifications.Email.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceNotifications.Email;

/// <summary>
/// Factory for creating <see cref="EmailNotificationService"/> instances.
/// </summary>
/// <remarks>
/// <para>
/// Registered as singleton in DI. Dependencies via constructor, config via CreateNotification().
/// </para>
/// <para>
/// This factory follows the MessageLogging pattern: all operations are logged via
/// <see cref="EmailNotificationFactoryLogger"/> and messages are returned in results.
/// Exceptions are caught, logged, and returned - never rethrown.
/// </para>
/// </remarks>
public sealed class EmailNotificationFactory : IEmailNotificationFactory
{
    private readonly ILogger<EmailNotificationFactory> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IOutboundAddressPolicy _outboundAddresses;
    private readonly IRecipientDomainPolicy _recipientDomains;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailNotificationFactory"/> class.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="loggerFactory">The logger factory for creating service instance loggers.</param>
    /// <param name="outboundAddresses">The addresses the platform administrator allows the host to call; the mail server's is judged against them.</param>
    /// <param name="recipientDomains">The domains the platform administrator allows the host to send mail to.</param>
    public EmailNotificationFactory(
        ILogger<EmailNotificationFactory> logger,
        ILoggerFactory loggerFactory,
        IOutboundAddressPolicy outboundAddresses,
        IRecipientDomainPolicy recipientDomains)
    {
        _outboundAddresses = outboundAddresses ?? throw new ArgumentNullException(nameof(outboundAddresses));
        _recipientDomains = recipientDomains ?? throw new ArgumentNullException(nameof(recipientDomains));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
    }

    /// <inheritdoc/>
    public Task<IGenericResult<INotificationService>> CreateNotification(EmailNotificationConfiguration configuration)
    {
        if (configuration == null)
        {
            return Task.FromResult<IGenericResult<INotificationService>>(
                GenericResult<INotificationService>.Failure(
                    EmailNotificationFactoryLogger.ConfigurationNull(_logger)));
        }

        try
        {
            EmailNotificationFactoryLogger.CreatingNotification(_logger, configuration.Name);

            // Get a scoped logger for the notification service instance
            var serviceLogger = _loggerFactory.CreateLogger<EmailNotificationService>();

            var service = new EmailNotificationService(serviceLogger, configuration, _outboundAddresses, _recipientDomains);

            EmailNotificationFactoryLogger.NotificationCreated(
                _logger,
                configuration.Name,
                configuration.SmtpHost);

            return Task.FromResult<IGenericResult<INotificationService>>(
                GenericResult<INotificationService>.Success(service));
        }
        catch (Exception ex)
        {
            return Task.FromResult<IGenericResult<INotificationService>>(
                GenericResult<INotificationService>.Failure(
                    EmailNotificationFactoryLogger.CreationFailed(_logger, configuration.Name, ex.Message)));
        }
    }

    /// <inheritdoc/>
    public async Task<IGenericResult<IPlatformNotification>> CreateNotification(IGenericConfiguration configuration)
    {
        if (configuration == null)
        {
            return GenericResult<IPlatformNotification>.Failure(
                EmailNotificationFactoryLogger.ConfigurationNull(_logger));
        }

        if (configuration is not EmailNotificationConfiguration emailConfig)
        {
            return GenericResult<IPlatformNotification>.Failure(
                EmailNotificationFactoryLogger.InvalidConfigurationType(
                    _logger,
                    configuration.GetType().Name));
        }

        var result = await CreateNotification(emailConfig).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return result.ToNewResult<IPlatformNotification>();
        }

        return GenericResult<IPlatformNotification>.Success(result.Value!);
    }

    /// <inheritdoc/>
    IGenericResult<INotificationService> IServiceFactory<INotificationService, EmailNotificationConfiguration>.Create(
        EmailNotificationConfiguration configuration)
    {
        if (configuration == null)
        {
            return GenericResult<INotificationService>.Failure(
                EmailNotificationFactoryLogger.ConfigurationNull(_logger));
        }

        try
        {
            EmailNotificationFactoryLogger.CreatingNotification(_logger, configuration.Name);

            var serviceLogger = _loggerFactory.CreateLogger<EmailNotificationService>();
            var service = new EmailNotificationService(serviceLogger, configuration, _outboundAddresses, _recipientDomains);

            EmailNotificationFactoryLogger.NotificationCreated(
                _logger,
                configuration.Name,
                configuration.SmtpHost);

            return GenericResult<INotificationService>.Success(service);
        }
        catch (Exception ex)
        {
            return GenericResult<INotificationService>.Failure(
                EmailNotificationFactoryLogger.CreationFailed(_logger, configuration.Name, ex.Message));
        }
    }

    /// <inheritdoc/>
    IGenericResult<INotificationService> IServiceFactory<INotificationService>.Create(
        IGenericConfiguration configuration)
    {
        if (configuration == null)
        {
            return GenericResult<INotificationService>.Failure(
                EmailNotificationFactoryLogger.ConfigurationNull(_logger));
        }

        if (configuration is not EmailNotificationConfiguration emailConfig)
        {
            return GenericResult<INotificationService>.Failure(
                EmailNotificationFactoryLogger.InvalidConfigurationType(
                    _logger,
                    configuration.GetType().Name));
        }

        try
        {
            EmailNotificationFactoryLogger.CreatingNotification(_logger, emailConfig.Name);

            var serviceLogger = _loggerFactory.CreateLogger<EmailNotificationService>();
            var service = new EmailNotificationService(serviceLogger, emailConfig, _outboundAddresses, _recipientDomains);

            EmailNotificationFactoryLogger.NotificationCreated(
                _logger,
                emailConfig.Name,
                emailConfig.SmtpHost);

            return GenericResult<INotificationService>.Success(service);
        }
        catch (Exception ex)
        {
            return GenericResult<INotificationService>.Failure(
                EmailNotificationFactoryLogger.CreationFailed(_logger, emailConfig.Name, ex.Message));
        }
    }

    /// <inheritdoc/>
    IGenericResult<T> IServiceFactory.Create<T>(IGenericConfiguration configuration)
    {
        if (configuration == null)
        {
            return GenericResult<T>.Failure(
                EmailNotificationFactoryLogger.ConfigurationNull(_logger));
        }

        if (configuration is not EmailNotificationConfiguration emailConfig)
        {
            return GenericResult<T>.Failure(
                EmailNotificationFactoryLogger.InvalidConfigurationType(
                    _logger,
                    configuration.GetType().Name));
        }

        try
        {
            EmailNotificationFactoryLogger.CreatingNotification(_logger, emailConfig.Name);

            var serviceLogger = _loggerFactory.CreateLogger<EmailNotificationService>();
            var service = new EmailNotificationService(serviceLogger, emailConfig, _outboundAddresses, _recipientDomains);

            EmailNotificationFactoryLogger.NotificationCreated(
                _logger,
                emailConfig.Name,
                emailConfig.SmtpHost);

            if (service is T typedService)
            {
                return GenericResult<T>.Success(typedService);
            }

            return GenericResult<T>.Failure(
                EmailNotificationFactoryLogger.UnexpectedNotificationType(_logger, typeof(T).Name));
        }
        catch (Exception ex)
        {
            return GenericResult<T>.Failure(
                EmailNotificationFactoryLogger.CreationFailed(_logger, emailConfig.Name, ex.Message));
        }
    }

    /// <inheritdoc/>
    IGenericResult<IGenericService> IServiceFactory.Create(IGenericConfiguration configuration)
    {
        if (configuration == null)
        {
            return GenericResult<IGenericService>.Failure(
                EmailNotificationFactoryLogger.ConfigurationNull(_logger));
        }

        if (configuration is not EmailNotificationConfiguration emailConfig)
        {
            return GenericResult<IGenericService>.Failure(
                EmailNotificationFactoryLogger.InvalidConfigurationType(
                    _logger,
                    configuration.GetType().Name));
        }

        try
        {
            EmailNotificationFactoryLogger.CreatingNotification(_logger, emailConfig.Name);

            var serviceLogger = _loggerFactory.CreateLogger<EmailNotificationService>();
            var service = new EmailNotificationService(serviceLogger, emailConfig, _outboundAddresses, _recipientDomains);

            EmailNotificationFactoryLogger.NotificationCreated(
                _logger,
                emailConfig.Name,
                emailConfig.SmtpHost);

            return GenericResult<IGenericService>.Success(service);
        }
        catch (Exception ex)
        {
            return GenericResult<IGenericService>.Failure(
                EmailNotificationFactoryLogger.CreationFailed(_logger, emailConfig.Name, ex.Message));
        }
    }
}
