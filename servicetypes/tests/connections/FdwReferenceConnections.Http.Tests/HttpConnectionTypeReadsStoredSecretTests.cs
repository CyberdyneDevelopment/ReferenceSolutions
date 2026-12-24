using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// An Http connection is asked at start-up whether it reads a stored secret (FDW-6387, FDW-6331): one that names no authentication method
/// reads none, so a schema valid on 1.5 (an Http connection with a base URL and no method) registers on 1.6. The same connection is still
/// refused by <c>CredentialSlots</c> where connections are saved and read (Connections-20004), and no method is read as <c>None</c>.
/// </summary>
public sealed class HttpConnectionTypeReadsStoredSecretTests
{
    private readonly IConnectionType _sut = new HttpConnectionType();

    private static HttpConnectionConfiguration Connection(string authenticationType) => new()
    {
        Name = "synthetic-echo",
        BaseUrl = "https://echo.example.test",
        AuthenticationType = authenticationType,
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatNamesNoAuthenticationMethodReadsNoSecret()
    {
        var reads = _sut.ReadsStoredSecret(Connection(string.Empty), NullLogger.Instance);

        reads.IsSuccess.ShouldBeTrue(reads.CurrentMessage);
        reads.Value.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatNamesNoMethodIsStillRefusedItsCredentialSlotsAndNotReadAsNone()
    {
        var slots = _sut.CredentialSlots(Connection(string.Empty), NullLogger.Instance);

        slots.IsSuccess.ShouldBeFalse();
        slots.CurrentMessage.ShouldNotBeNull().ShouldContain("names no authentication method");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AMethodWhoseCredentialIsASecretReadsAStoredSecret()
    {
        _sut.ReadsStoredSecret(Connection("Bearer"), NullLogger.Instance).Value.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AMethodThatReadsNoSecretReadsNone()
    {
        var reads = _sut.ReadsStoredSecret(Connection("None"), NullLogger.Instance);

        reads.IsSuccess.ShouldBeTrue(reads.CurrentMessage);
        reads.Value.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AMethodTheKindDoesNotKnowIsRefusedNotReadAsNoSecret()
    {
        var reads = _sut.ReadsStoredSecret(Connection("Bearr"), NullLogger.Instance);

        reads.IsSuccess.ShouldBeFalse();
        reads.CurrentMessage.ShouldNotBeNull().ShouldContain("Bearr");
    }
}
