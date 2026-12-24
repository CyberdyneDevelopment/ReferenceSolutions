using System.Collections.Generic;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.PostgreSql.Tests;

/// <summary>
/// FDW-9302: a stored PostgreSql connection is opened only when an administrator stated a credential reference the platform did not mint,
/// so this kind has to say which of its credential fields name such a reference. The refusal itself is made once, in the framework's
/// connection provider, from these slots.
/// </summary>
public sealed class PostgreSqlExternalCredentialReferenceTests
{
    private const string Manager = "CompanyVault";
    private const string External = "prod-credential";
    private const string Minted = "Connection-0123456789abcdef0123456789abcdef-SecretKeyName";

    private readonly IConnectionType _sut = new PostgreSqlConnectionType();

    private static PostgreSqlConnectionConfiguration Connection(string method, string? manager, string? key) => new()
    {
        Name = "Platform",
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
        var slots = _sut.CredentialSlots(Connection("Password", Manager, External), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void AReferenceThePlatformMintedIsNotExternal()
    {
        var slots = _sut.CredentialSlots(Connection("Password", "Secrets", Minted), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "SecretReference")]
    public void ANamedManagerWithNoKeyIsNotExternal()
    {
        var slots = _sut.CredentialSlots(Connection("Password", Manager, null), NullLogger.Instance);

        slots.IsSuccess.ShouldBeTrue(slots.CurrentMessage);
        ConnectionCredentialSecretName.IsExternal(slots.Value!).ShouldBeFalse();
    }
}
