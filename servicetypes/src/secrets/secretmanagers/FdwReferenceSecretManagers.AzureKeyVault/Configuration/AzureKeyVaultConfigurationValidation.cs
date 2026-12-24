using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Validation.Configuration;

namespace FdwReferenceSecretManagers.AzureKeyVault.Configuration;

/// <summary>
/// The validator every save of <see cref="AzureKeyVaultConfiguration"/> runs (FDW-8561).
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ConfigurationValidators), "AzureKeyVaultConfiguration")]
public sealed class AzureKeyVaultConfigurationValidation : ValidatedConfiguration<AzureKeyVaultConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AzureKeyVaultConfigurationValidation"/> class.
    /// </summary>
    public AzureKeyVaultConfigurationValidation()
        : base("AzureKeyVaultConfiguration", new AzureKeyVaultConfigurationValidator())
    {
    }
}
