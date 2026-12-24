using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Notifications;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Endpoints;
using Fdw.Services.Notifications.Endpoints.Logging;
using Fdw.Services.Outbound;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Settings;
using Fdw.Web.RestEndpoints.Crud;
using Fdw.Web.RestEndpoints.Security;
using Microsoft.Extensions.Logging;

namespace FdwReferenceNotifications.Endpoints;

/// <summary>
/// Endpoint to create a new notification configuration (POST /notifications).
/// </summary>
[ExcludeFromCodeCoverage]
public class CreateNotificationEndpoint
    : CrudCreateEndpointBase<CreateNotificationRequest, NotificationDetailDto>
{
    private readonly INotificationConfigurationProvider _provider;
    private readonly Lazy<IEffectiveSettingsProvider> _settings;
    private readonly IOutboundAddressPolicy _outboundAddresses;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateNotificationEndpoint"/> class.
    /// </summary>
    public CreateNotificationEndpoint(
        ILogger<CreateNotificationEndpoint> logger, INotificationConfigurationProvider provider, Lazy<IEffectiveSettingsProvider> settings,
        IOutboundAddressPolicy outboundAddresses)
        : base(logger)
    {
        _provider = provider;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _outboundAddresses = outboundAddresses;
    }

    /// <inheritdoc />
    protected override string ResourceName => "notifications";

    /// <inheritdoc />
    protected override string GetResourceName(CreateNotificationRequest request) => request.Name;

    protected override async Task<IGenericResult<bool>> CheckExists(
        CreateNotificationRequest request,
        CancellationToken ct)
    {
        var existingResult = await _provider.Get(request.Name, ct).ConfigureAwait(false);
        return existingResult.IsFailure ? existingResult.ToNewResult<bool>() : GenericResult<bool>.Success(existingResult.Value != null);
    }

    /// <inheritdoc />
    protected override async Task<IGenericResult<NotificationDetailDto>> Create(
        CreateNotificationRequest request,
        CancellationToken ct)
    {
        // Why the type comes from NotificationServiceTypes: it is the collection the application registered its notification types in,
        // and each type declares the settings it needs and makes its own configuration, so no list of types is written here.
        var type = NotificationServiceTypes.All().Values.FirstOrDefault(
            candidate => string.Equals(candidate.Name, request.NotificationType, StringComparison.OrdinalIgnoreCase));
        if (type is null)
        {
            return GenericResult<NotificationDetailDto>.Failure(
                NotificationEndpointLog.UnknownNotificationImplementation(
                    Logger, request.Name, request.NotificationType,
                    string.Join(", ", NotificationServiceTypes.All().Values.Select(known => known.Name).OrderBy(name => name, StringComparer.Ordinal))));
        }

        // Name, Domain and Implementation are not set here: Save stamps them from its own arguments,
        // and the implementation row does not persist them -- they belong to the domain row.
        // What the request leaves out takes the caller's tenant's setting (FDW-3580): "make it configurable ... in configuration and not hardcoded".
        var tenantId = new ClaimsPrincipalAuthenticationContext(User).ActiveTenantId;
        var enabled = await InstanceDefault.Resolve(
            request.IsEnabled, _settings, DefaultValueSettings.DefaultNotificationChannelIsEnabled, tenantId, "notification", request.Name, "IsEnabled", Logger, ct).ConfigureAwait(false);
        if (enabled.IsFailure)
        {
            return enabled.ToNewResult<NotificationDetailDto>();
        }

        var config = type.NewConfiguration();
        config.IsEnabled = enabled.Value;

        // Why through IDescribedConfiguration: the notification contract holds no description (FDW-9830); a type whose configuration keeps one states the interface
        // (FDW-9831). A text stated for a type that keeps none is refused, never dropped.
        if (config is IDescribedConfiguration described)
        {
            described.Description = request.Description;
        }
        else if (request.Description is not null)
        {
            return GenericResult<NotificationDetailDto>.Failure(
                FdwReferenceMessagingAnswerLog.NotificationTypeKeepsNoDescription(Logger, request.Name, type.Name));
        }

        config.SecretManagerName = request.SecretManagerName;
        config.SecretKeyName = request.SecretKeyName;

        // Only a platform administrator states which secret a notification reads; the administrator is recorded with it (FDW-9223).
        var stated = SecretReferenceRoute.Admit(
            request.Name, before: null, beforeStatedBy: null, SecretReference.Of(config), User, Resolve<ISystemRoleConfiguration>(), Logger);
        if (stated.IsFailure)
        {
            return stated.ToNewResult<NotificationDetailDto>();
        }

        config.SecretReferenceStatedBy = stated.Value;

        var applied = await NotificationSettings.ApplyNew(type, config, request.Settings, _settings, tenantId, request.Name, Logger, ct).ConfigureAwait(false);
        if (applied.IsFailure)
        {
            return applied.ToNewResult<NotificationDetailDto>();
        }

        // A channel is saved only when every address it would call is one the platform administrator allows (FDW-9245).
        var reachable = await NotificationAddressGate.Admit(type, config, _outboundAddresses, Logger, ct).ConfigureAwait(false);
        if (reachable.IsFailure)
        {
            return reachable.ToNewResult<NotificationDetailDto>();
        }

        var saveResult = await _provider
            .Save(config, "Notification", type.Name, request.Name, ct)
            .ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            return saveResult.ToNewResult<NotificationDetailDto>();
        }

        return GenericResult<NotificationDetailDto>.Success(new NotificationDetailDto
        {
            Id = config.Id,
            Name = request.Name,
            Implementation = type.Name,
            Description = (config as IDescribedConfiguration)?.Description,
            IsEnabled = config.IsEnabled,
            SecretManagerName = config.SecretManagerName,
            SecretKeyName = config.SecretKeyName
        });
    }

    protected override Task SendCreatedResponse(NotificationDetailDto detail, CancellationToken ct)
        => Send.ResponseAsync(detail, 201, ct);

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Notifications");
    }
}
