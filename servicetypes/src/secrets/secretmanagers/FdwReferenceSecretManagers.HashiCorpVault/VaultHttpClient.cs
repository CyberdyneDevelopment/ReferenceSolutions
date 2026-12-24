using System;
using Microsoft.Extensions.DependencyInjection;

namespace FdwReferenceSecretManagers.HashiCorpVault;

/// <summary>
/// The named <c>HttpClient</c> the Vault secret manager uses.
/// </summary>
/// <remarks>
/// Registered through <c>IHttpClientFactory</c> so socket handlers are pooled and recycled. A secret
/// manager that news up its own client per instance either exhausts sockets or pins stale DNS, and
/// the thing every other service reads its credentials through must not become the reason they stop.
/// </remarks>
public static class VaultHttpClient
{
    /// <summary>The name this client is registered and resolved under.</summary>
    public const string Name = "Fdw.SecretManagers.HashiCorpVault";

    /// <summary>
    /// The timeout <see cref="Register"/> gives the named client. No secret manager uses it: the factory sets each one's own (FDW-8562).
    /// </summary>
    /// <remarks>
    /// A secret manager's timeout is <c>RequestTimeoutSeconds</c> on its row, else the default the HashiCorpVault type declares. It is
    /// bounded because a secret read sits in front of whatever needed the secret: an unbounded wait turns a slow Vault into a stalled
    /// application rather than a clean, diagnosable failure.
    /// </remarks>
    [Obsolete("No secret manager uses this value (FDW-8562). Set RequestTimeoutSeconds on the secret manager's row, or change the default the HashiCorpVault type declares when the host registers its services.")]
    public static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Registers the named client, idempotently.</summary>
    /// <param name="services">The service collection to register into.</param>
    [Obsolete("The HashiCorpVault type registers this client itself, and its factory sets each secret manager's own timeout (FDW-8562). Remove this call.")]
    public static void Register(IServiceCollection services)
        => services.AddHttpClient(Name, client => client.Timeout = Timeout);
}
