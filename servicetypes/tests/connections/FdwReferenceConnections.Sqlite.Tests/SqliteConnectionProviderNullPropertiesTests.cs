using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sqlite;
using Fdw.Services.SecretManagers.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.Sqlite.Tests;

/// <summary>
/// A Sqlite connection whose authentication method reads values and that states none is refused, naming it, with its own coded message; it is not read as one with an
/// empty set (FDW-6360). A method that reads none needs none stated.
/// </summary>
public sealed class SqliteConnectionProviderNullPropertiesTests
{
    private readonly Mock<ISqliteConnectionFactory> _factory = new();

    private SqliteConnectionProvider Provider() => new(_factory.Object, Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor());

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AMethodThatReadsValuesAndStatesNoneIsRefusedNamingTheConnection()
    {
        var configuration = new SqliteConnectionConfiguration { Name = "Platform", AuthenticationType = "EncryptionKey", AdditionalProperties = null! };

        var result = await Provider().Create(configuration, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[^1].Code.ShouldNotBeNull().ShouldEndWith("-21104");
        result.CurrentMessage.ShouldNotBeNull().ShouldContain("Platform");
        _factory.Verify(f => f.Create(It.IsAny<SqliteConnectionConfiguration>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AMethodThatReadsNoValuesNeedsNoneStated()
    {
        var configuration = new SqliteConnectionConfiguration { Name = "Platform", AuthenticationType = "None", AdditionalProperties = null! };
        _factory
            .Setup(f => f.Create(It.IsAny<SqliteConnectionConfiguration>(), (string?)null))
            .Returns(GenericResult<IGenericConnection>.Success(Mock.Of<IGenericConnection>()));

        var result = await Provider().Create(configuration, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
    }
}
