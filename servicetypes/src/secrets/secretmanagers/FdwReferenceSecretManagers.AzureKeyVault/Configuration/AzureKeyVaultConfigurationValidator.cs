using System;
using System.Collections.Generic;
using Fdw.Conventions;
using System.Linq;
using FdwReferenceSecretManagers.AzureKeyVault.Logging;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.AzureKeyVault.Configuration;

/// <summary>
/// Validator for Azure Key Vault configuration.
/// </summary>
/// <remarks>
/// Validates Azure Key Vault configuration settings to ensure proper authentication
/// and connection parameters are provided based on the selected authentication method.
/// </remarks>
public sealed class AzureKeyVaultConfigurationValidator : AbstractValidator<AzureKeyVaultConfiguration>
{
    private static readonly string[] ValidAuthenticationMethods =
    [
        "ManagedIdentity",
        "ServicePrincipal",
        "Certificate",
        "DeviceCode"
    ];

    private readonly ILogger<AzureKeyVaultConfigurationValidator> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureKeyVaultConfigurationValidator"/> class.
    /// </summary>
    /// <param name="logger">The logger a refused address or an undeclared host list is written to.</param>
    public AzureKeyVaultConfigurationValidator(ILogger<AzureKeyVaultConfigurationValidator>? logger = null)
    {
        _logger = logger ?? NullLogger<AzureKeyVaultConfigurationValidator>.Instance;
        ConfigureBasicValidation();
        ConfigureStoredSecretValidation();
        ConfigureAuthenticationValidation();
        ConfigureOptionalSettingsValidation();
    }

    // Why every authentication method: a secret in a row is readable whether or not the method uses it (FDW-8561). Why each rule is on whether the
    // field is empty and not on the field: FluentValidation copies a rule's value into its failure (AttemptedValue), which would carry the secret out.
    private void ConfigureStoredSecretValidation()
    {
        RuleFor(x => string.IsNullOrEmpty(x.ClientSecret))
            .Equal(true)
            .OverridePropertyName(nameof(AzureKeyVaultConfiguration.ClientSecret))
            .WithMessage("ClientSecret must not be stated: store the client secret in a secret manager and state ClientSecretManagerName and ClientSecretKeyName.");

        RuleFor(x => string.IsNullOrEmpty(x.CertificatePassword))
            .Equal(true)
            .OverridePropertyName(nameof(AzureKeyVaultConfiguration.CertificatePassword))
            .WithMessage("CertificatePassword must not be stated: a password-protected certificate file is not supported, and a secret is never stored in a row.");
    }

    private void ConfigureBasicValidation()
    {
        RuleFor(x => x.VaultUri)
            .NotEmpty()
            .WithMessage("VaultUri is required.")
            .Custom(CheckVaultHost);

        RuleFor(x => x.AuthenticationMethod)
            .NotEmpty()
            .WithMessage("AuthenticationMethod is required.")
            .Must(BeValidAuthenticationMethod)
            .WithMessage($"AuthenticationMethod must be one of: {string.Join(", ", ValidAuthenticationMethods)}");
    }

    private void ConfigureAuthenticationValidation()
    {
        ConfigureServicePrincipalValidation();
        ConfigureCertificateValidation();
        ConfigureManagedIdentityValidation();
    }

    private void ConfigureServicePrincipalValidation()
    {
        When(x => string.Equals(x.AuthenticationMethod, "ServicePrincipal", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.TenantId)
                .NotEmpty()
                .WithMessage("TenantId is required for ServicePrincipal authentication.")
                .Must(BeValidGuid)
                .WithMessage("TenantId must be a valid GUID.");

            RuleFor(x => x.ClientId)
                .NotEmpty()
                .WithMessage("ClientId is required for ServicePrincipal authentication.")
                .Must(BeValidGuid)
                .WithMessage("ClientId must be a valid GUID.");

            RuleFor(x => x.ClientSecretManagerName)
                .NotEmpty()
                .WithMessage("ClientSecretManagerName is required for ServicePrincipal authentication.");

            RuleFor(x => x.ClientSecretKeyName)
                .NotEmpty()
                .WithMessage("ClientSecretKeyName is required for ServicePrincipal authentication.");
        });
    }

    private void ConfigureCertificateValidation()
    {
        When(x => string.Equals(x.AuthenticationMethod, "Certificate", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.TenantId)
                .NotEmpty()
                .WithMessage("TenantId is required for Certificate authentication.")
                .Must(BeValidGuid)
                .WithMessage("TenantId must be a valid GUID.");

            RuleFor(x => x.ClientId)
                .NotEmpty()
                .WithMessage("ClientId is required for Certificate authentication.")
                .Must(BeValidGuid)
                .WithMessage("ClientId must be a valid GUID.");

            RuleFor(x => x.CertificatePath)
                .NotEmpty()
                .WithMessage("CertificatePath is required for Certificate authentication.")
                .Must(BeValidCertificatePath)
                .WithMessage("CertificatePath must have a .pfx or .p12 extension.");
        });
    }

    private void ConfigureManagedIdentityValidation()
    {
        When(x => string.Equals(x.AuthenticationMethod, "ManagedIdentity", StringComparison.OrdinalIgnoreCase) &&
                 !string.IsNullOrWhiteSpace(x.ManagedIdentityId), () =>
        {
            RuleFor(x => x.ManagedIdentityId)
                .Must(BeValidManagedIdentityId)
                .WithMessage("ManagedIdentityId must be a valid GUID, object ID, or resource ID.");
        });
    }

    private void ConfigureOptionalSettingsValidation()
    {
        ConfigureTimeoutValidation();
        ConfigurePageSizeValidation();
        ConfigureRetryPolicyValidation();
        ConfigureHeadersValidation();
    }

    private void ConfigureTimeoutValidation()
    {
        When(x => x.Timeout.HasValue, () =>
        {
            RuleFor(x => x.Timeout)
                .Must(timeout => timeout!.Value.TotalSeconds >= 1 && timeout.Value.TotalMinutes <= 10)
                .WithMessage("Timeout must be between 1 second and 10 minutes.");
        });
    }

    private void ConfigurePageSizeValidation()
    {
        When(x => x.MaxSecretsPerPage.HasValue, () =>
        {
            RuleFor(x => x.MaxSecretsPerPage)
                .InclusiveBetween(1, 25)
                .WithMessage("MaxSecretsPerPage must be between 1 and 25.");
        });
    }

    private void ConfigureRetryPolicyValidation()
    {
        When(x => x.RetryPolicy?.Count > 0, () =>
        {
            RuleFor(x => x.RetryPolicy)
                .Must(HaveValidRetryPolicySettings)
                .WithMessage("RetryPolicy contains invalid settings.");
        });
    }

    private void ConfigureHeadersValidation()
    {
        When(x => x.AdditionalHeaders?.Count > 0, () =>
        {
            RuleFor(x => x.AdditionalHeaders)
                .Must(HaveValidHeaders)
                .WithMessage("AdditionalHeaders contains invalid header names or values.");
        });
    }

    // Why the hosts are read here and not when the validator is built: the type declares them and a host changes them when it registers, after this
    // validator exists (FDW-8804). When they cannot be read the save is refused with that fault's text; no host is assumed.
    private void CheckVaultHost(string? vaultUri, ValidationContext<AzureKeyVaultConfiguration> context)
    {
        var suffixes = AzureKeyVaultHostSuffixes.Resolve(_logger);
        if (suffixes.IsFailure || suffixes.Value is not { } accepted)
        {
            context.AddFailure(nameof(AzureKeyVaultConfiguration.VaultUri), string.Join(" ", suffixes.Messages.Select(message => message.Message)));
            return;
        }

        if (!IsHttpsOnAcceptedHost(vaultUri, accepted))
            context.AddFailure(
                nameof(AzureKeyVaultConfiguration.VaultUri),
                AzureKeyVaultHostLog.VaultUriHostRefused(_logger, string.Join(", ", accepted)).Message);
    }

    private static bool IsHttpsOnAcceptedHost(string? vaultUri, IReadOnlyList<string> suffixes)
    {
        if (!Uri.TryCreate(vaultUri, UriKind.Absolute, out var uri))
            return false;

        return string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) &&
               suffixes.Any(suffix => uri.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool BeValidAuthenticationMethod(string? authenticationMethod)
    {
        if (string.IsNullOrWhiteSpace(authenticationMethod))
            return false;

        return ValidAuthenticationMethods.Any(method =>
            string.Equals(method, authenticationMethod, StringComparison.OrdinalIgnoreCase));
    }

    private static bool BeValidGuid(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && Guid.TryParse(value, out _);
    }

    private static bool BeValidCertificatePath(string? certificatePath)
    {
        if (string.IsNullOrWhiteSpace(certificatePath))
            return false;

        var extension = System.IO.Path.GetExtension(certificatePath).ToLowerInvariant();
        return string.Equals(extension, ".pfx", StringComparison.Ordinal) ||
               string.Equals(extension, ".p12", StringComparison.Ordinal);
    }

    private static bool BeValidManagedIdentityId(string? managedIdentityId)
    {
        if (string.IsNullOrWhiteSpace(managedIdentityId))
            return false;

        // Check if it's a GUID (client ID or object ID)
        if (Guid.TryParse(managedIdentityId, out _))
            return true;

        // Check if it's a resource ID (starts with /subscriptions/)
        return managedIdentityId.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase);
    }

    [ConventionOverride(MaxCyclomaticComplexity = 20)]
    private static bool HaveValidRetryPolicySettings(IReadOnlyDictionary<string, object>? retryPolicy)
    {
        if (retryPolicy == null || retryPolicy.Count == 0)
            return true;

        // Validate MaxRetries
        if (retryPolicy.TryGetValue("MaxRetries", out var maxRetriesObj) &&
            maxRetriesObj is int maxRetries &&
            (maxRetries < 0 || maxRetries > 10))
        {
            return false;
        }

        // Validate InitialDelay
        if (retryPolicy.TryGetValue("InitialDelay", out var initialDelayObj) &&
            initialDelayObj is TimeSpan initialDelay &&
            (initialDelay.TotalMilliseconds < 100 || initialDelay.TotalSeconds > 60))
        {
            return false;
        }

        // Validate MaxDelay
        if (retryPolicy.TryGetValue("MaxDelay", out var maxDelayObj) &&
            maxDelayObj is TimeSpan maxDelay &&
            (maxDelay.TotalSeconds < 1 || maxDelay.TotalMinutes > 5))
        {
            return false;
        }

        // Validate BackoffMultiplier
        if (retryPolicy.TryGetValue("BackoffMultiplier", out var multiplierObj) &&
            multiplierObj is double multiplier &&
            (multiplier < 1.0 || multiplier > 10.0))
        {
            return false;
        }

        return true;
    }

    private static bool HaveValidHeaders(IReadOnlyDictionary<string, string>? headers)
    {
        if (headers == null || headers.Count == 0)
            return true;

        foreach (var header in headers)
        {
            // Check for valid header name (no spaces, special characters)
            if (string.IsNullOrWhiteSpace(header.Key) ||
                header.Key.Any(c => char.IsWhiteSpace(c) || c == ':'))
            {
                return false;
            }

            // Check for valid header value (not null)
            if (header.Value == null)
            {
                return false;
            }
        }

        return true;
    }
}