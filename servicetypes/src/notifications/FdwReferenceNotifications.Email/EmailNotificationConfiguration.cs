using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Configuration;
using Fdw.Data;
using Fdw.Services.Abstractions;
using Fdw.Services.Notifications.Abstractions;

namespace FdwReferenceNotifications.Email;

/// <summary>
/// Configuration for email notification services.
/// </summary>
/// <remarks>
/// <para>
/// This configuration inherits common properties (Id, Name, Implementation, etc.)
/// from <c>NotificationConfiguration</c> and adds email-specific settings
/// like SMTP host, port, authentication, and sender details.
/// </para>
/// </remarks>
[ExcludeFromCodeCoverage]
[GenerateMapper]
[ManagedConfiguration( ServiceCategory = "Notification",
    ServiceType = "Email")]
public sealed partial class EmailNotificationConfiguration : INotificationImplementationConfiguration, IDescribedConfiguration
{
    /// <inheritdoc/>
    public Guid Id { get; set; }

    /// <inheritdoc/>
    // Why it maps with no column of its own: the name is the domain's, and there is one
    // name for a configured member. The domain provider joins the domain row to this one,
    // and the join's result set is what carries it in.
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the domain this implementation belongs to.</summary>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Domain { get; set; } = string.Empty;

    /// <inheritdoc/>
    /// <remarks>Set by the provider from the domain row; never persisted.</remarks>
    public string Implementation { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the service lifetime for DI registration.
    /// </summary>
    public IServiceLifetime Lifetime { get; set; } = ServiceLifetimes.Transient;

    /// <summary>
    /// Gets or sets whether this notification channel is enabled.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Gets or sets the name of the secret manager to use for retrieving secrets.
    /// </summary>
    public string? SecretManagerName { get; set; }

    /// <summary>
    /// Gets or sets the key name within the secret manager to retrieve.
    /// </summary>
    public string? SecretKeyName { get; set; }

    /// <inheritdoc/>
    /// <remarks>Kept on the domain row with the secret reference; only a platform administrator states the reference (FDW-9223).</remarks>
    public Guid? SecretReferenceStatedBy { get; set; }

    /// <summary>Gets or sets what the notification is for, or <see langword="null"/> when none is stated.</summary>
    /// <remarks>
    /// Kept in the descriptions table under the type Notification (FDW-7203), never on the notification's rows. The notification provider writes and fills it only for a
    /// configuration that states <see cref="IDescribedConfiguration"/>, which is why this one does (FDW-9831): without it a saved text is not written and a read leaves it empty.
    /// </remarks>
    public string? Description { get; set; }

    // ========================================
    // Email-specific fields
    // ========================================

    /// <summary>
    /// Gets or sets the SMTP server host.
    /// </summary>
    public string SmtpHost { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SMTP server port.
    /// </summary>
    public int SmtpPort { get; set; }

    /// <summary>
    /// Gets or sets whether to use SSL/TLS.
    /// </summary>
    public bool UseSsl { get; set; }

    /// <summary>
    /// Gets or sets the SMTP authentication username.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// Gets or sets the SMTP authentication password.
    /// </summary>
    [SecretValue]
    public string? Password { get; set; }

    /// <summary>
    /// Gets or sets the sender email address.
    /// </summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the sender display name.
    /// </summary>
    public string? FromName { get; set; }

    /// <summary>
    /// Gets or sets the reply-to email address.
    /// </summary>
    public string? ReplyToAddress { get; set; }
}
