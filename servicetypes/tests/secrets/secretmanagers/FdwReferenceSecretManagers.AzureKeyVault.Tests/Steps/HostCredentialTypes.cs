using System.Runtime.CompilerServices;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>Adds this assembly's credential type to the open collection, as a host's assembly does.</summary>
/// <remarks>The collection takes no new member after its first read, so a module initializer adds it when the assembly loads.</remarks>
internal static class HostCredentialTypes
{
    [ModuleInitializer]
    internal static void Register()
    {
        AzureCredentialTypes.RegisterMember(new ThrowsWithItsSecretCredentialType());
        AzureCredentialTypes.RegisterMember(new TokenThrowsItsSecretCredentialType());
    }
}
