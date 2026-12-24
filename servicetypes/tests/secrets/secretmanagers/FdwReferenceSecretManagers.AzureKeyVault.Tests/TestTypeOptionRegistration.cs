using System.Runtime.CompilerServices;
using Fdw.Services.SecretManagers;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Registration;
using Fdw.Validation.Configuration;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests;

/// <summary>
/// Registers the options this test assembly reaches across assemblies, as a host's generated registration does: a test assembly runs no host, and this one does not
/// run the registration generator, so without them the runner finds no validator for an Azure Key Vault row and answers VALIDATION-60001 (FDW-8561, FDW-8428), and the
/// validator finds no Azure Key Vault type to read the accepted host suffixes from and refuses every row (FDW-8804).
/// </summary>
internal static class TestTypeOptionRegistration
{
    [ModuleInitializer]
    internal static void Register()
    {
        // Why the type is registered here: the validator reads the hosts a vault address may be on from the registered type (FDW-8804). A host's generated module
        // initializer registers every type option of the assemblies it references; this assembly runs no such initializer, and a module constructor of the type's
        // assembly registers nothing. The registration is before any test or scenario reads, and freezes, the collection, and RegisterMember is idempotent.
        SecretManagerTypes.RegisterMember(new AzureKeyVaultSecretManagerType());
        ConfigurationValidators.RegisterMember(new AzureKeyVaultConfigurationValidation());
    }
}
