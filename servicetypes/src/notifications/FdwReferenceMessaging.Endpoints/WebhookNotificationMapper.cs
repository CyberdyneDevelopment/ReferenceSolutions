using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Outbound;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceNotifications.Webhook;

namespace FdwReferenceNotifications.Endpoints;

/// <summary>Moves a Webhook notification service between the request, the stored record and what is read back (FDW-1909).</summary>
internal static class WebhookNotificationMapper
{
    /// <summary>The notification domain the service belongs to.</summary>
    internal const string Domain = "Notification";

    /// <summary>The implementation the service is.</summary>
    internal const string Implementation = "Webhook";

    /// <summary>Reads the secret reference a request states.</summary>
    /// <param name="request">The stated service.</param>
    /// <returns>The manager and key it names.</returns>
    internal static SecretReference Reference(WebhookNotificationRequest request) => new(request.SecretManagerName, request.SecretKeyName);

    /// <summary>Success when the service states no address, or states one the platform administrator allows the host to call (FDW-9223).</summary>
    /// <remarks>The service posts to its address with a secret in a header, so the address is one the administrator's list allows; the request's validator already refuses an address that is not an absolute http or https address.</remarks>
    internal static async Task<IGenericResult> Reachable(WebhookNotificationRequest request, IOutboundAddressPolicy policy, CancellationToken cancellationToken)
        => Uri.TryCreate(request.Url, UriKind.Absolute, out var address)
            ? await policy.Check(address, cancellationToken).ConfigureAwait(false)
            : GenericResult.Success();

    /// <summary>Copies the stated service onto a record.</summary>
    /// <param name="request">The stated service; the validator has refused one that leaves a field out.</param>
    /// <param name="target">The record to write.</param>
    /// <param name="statedBy">The platform administrator the secret reference is recorded under, as the reservation decided it.</param>
    internal static void Apply(WebhookNotificationRequest request, WebhookNotificationConfiguration target, Guid? statedBy)
    {
        // Why the unwrapping: the validator refuses a request that does not state these, and nothing reaches here without passing it.
        target.IsEnabled = request.IsEnabled!.Value;
        target.Url = request.Url;
        target.Method = request.Method;
        target.ContentType = request.ContentType;
        target.PayloadTemplate = request.PayloadTemplate;
        target.RetryCount = request.RetryCount!.Value;
        target.TimeoutSeconds = request.TimeoutSeconds!.Value;
        target.SecretManagerName = request.SecretManagerName;
        target.SecretKeyName = request.SecretKeyName;
        target.SecretReferenceStatedBy = statedBy;
    }

    /// <summary>Reads a record back as the service it is.</summary>
    /// <param name="name">The service's name.</param>
    /// <param name="record">The stored record.</param>
    /// <returns>The service, carrying the names of its secret and never the secret.</returns>
    internal static WebhookNotificationDetail Detail(string name, WebhookNotificationConfiguration record) => new()
    {
        Id = record.Id,
        Name = name,
        IsEnabled = record.IsEnabled,
        Url = record.Url,
        Method = record.Method,
        ContentType = record.ContentType,
        PayloadTemplate = record.PayloadTemplate,
        RetryCount = record.RetryCount,
        TimeoutSeconds = record.TimeoutSeconds,
        SecretManagerName = record.SecretManagerName,
        SecretKeyName = record.SecretKeyName,
    };
}
