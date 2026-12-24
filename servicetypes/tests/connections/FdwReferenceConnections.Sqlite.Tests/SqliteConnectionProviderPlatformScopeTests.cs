using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;

namespace FdwReferenceConnections.Sqlite.Tests;

/// <summary>
/// FDW-9246: a secret the connection's stored reference states is looked up and read in the platform's scope, so it resolves in a tenant's request; a manager the platform did not state is refused, and the
/// caller's own session is back after each.
/// </summary>
public sealed class SqliteConnectionProviderPlatformScopeTests
{
    private static (AuthenticationContextAccessor Accessor, Mock<IAuthenticationContext> Caller, Mock<ISecretManagerProvider> Provider) Arrange()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;

        // The row policy answers a manager and a secret of the system tenant to the system context only.
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<SecretValue>.Success(new SecretValue("the-key", "the-secret"))
                : GenericResult<SecretValue>.Failure(new GenericMessage("no such secret")));
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get("Platform", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<ISecretManager>.Success(manager.Object)
                : GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));
        provider.Setup(p => p.Get("OtherTenant", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));
        return (accessor, caller, provider);
    }

    private static SqliteConnectionConfiguration Row(string managerName) => new()
    {
        Name = "partner",
        AuthenticationType = "EncryptionKey",
        AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["SecretKeyName"] = "the-key",
            ["SecretManagerName"] = managerName,
        },
    };

    [Fact]
    [Trait("Category", "Security")]
    public async Task APlatformStatedSecretIsReadInThePlatformsScopeAndTheCallersSessionIsBackAfter()
    {
        var (accessor, caller, provider) = Arrange();
        var connection = new Mock<IGenericConnection>();
        var factory = new Mock<ISqliteConnectionFactory>();
        factory.Setup(f => f.Create(It.IsAny<SqliteConnectionConfiguration>(), "the-secret"))
            .Returns(GenericResult<IGenericConnection>.Success(connection.Object));
        var subject = new SqliteConnectionProvider(factory.Object, provider.Object, accessor);

        var result = await subject.Create(Row("Platform"), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        accessor.Current.ShouldBeSameAs(caller.Object);
        accessor.Current!.IsSystemContext.ShouldBeFalse("no system context is left open after the read");
    }

    [Fact]
    [Trait("Category", "Security")]
    public async Task AManagerThePlatformDidNotStateIsRefusedAndNothingIsBuilt()
    {
        var (accessor, caller, provider) = Arrange();
        var factory = new Mock<ISqliteConnectionFactory>(MockBehavior.Strict);
        var subject = new SqliteConnectionProvider(factory.Object, provider.Object, accessor);

        var result = await subject.Create(Row("OtherTenant"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        accessor.Current.ShouldBeSameAs(caller.Object);
    }
}
