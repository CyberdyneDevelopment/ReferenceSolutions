using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// FDW-9302: a stored SQL auth (and Entra) connection is opened only when an administrator stated a credential reference the platform did not mint,
/// so this kind has to say which of its credential fields name such a reference. The refusal itself is made once, in the framework's
/// connection provider, from these slots.
/// </summary>
public sealed class MsSqlExternalCredentialReferenceTests
{
    private const string Manager = "CompanyVault";
    private const string External = "prod-credential";
    private const string Minted = "Connection-0123456789abcdef0123456789abcdef-SecretKeyName";

    private readonly IConnectionType _sut = new MsSqlConnectionType();

    private static MsSqlConnectionConfiguration Connection(string method, string? manager, string? key) => new()
    {
        Port = 1433, Encrypt = true, EnableConnectionPooling = true, MaxPoolSize = 100, Server = "localhost", DefaultSchema = "dbo", Name = "Warehouse",
        AuthenticationType = method,
        AdditionalProperties = new Dictionary<string, string?>
        {
            ["SecretManagerName"] = manager,
            ["SecretKeyName"] = key,
        },
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void AReferenceAPersonNamedIsExternal()
    {
        var slots = _sut.CredentialSlots(Connection("SqlAuth", Manager, External), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void AReferenceThePlatformMintedIsNotExternal()
    {
        var slots = _sut.CredentialSlots(Connection("SqlAuth", "Secrets", Minted), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void ANamedManagerWithNoKeyIsNotExternal()
    {
        var slots = _sut.CredentialSlots(Connection("SqlAuth", Manager, null), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void AnEntraConnectionReadsNoStoredSecretSoNeedsNoStampWhateverItsPropertiesName()
    {
        var slots = _sut.CredentialSlots(Connection("EntraId", Manager, External), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeFalse();
    }
}
