using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-9246: the secret manager a connection's stored reference names is looked up in the platform's scope, and the caller's own session is back once it is read.
/// </summary>
public sealed class HttpConnectionProviderPlatformScopeTests
{
    [Fact]
    [Trait("Category", "Security")]
    public async Task TheManagerAndTheSecretTheConnectionNamesAreReadInThePlatformsScopeAndTheCallersSessionIsBackAfter()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;

        var manager = new Mock<ISecretManager>();
        // The row policy answers a manager and a secret of the system tenant to the system context only.
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<SecretValue>.Success(new SecretValue("api-key", "the-key"))
                : GenericResult<SecretValue>.Failure(new GenericMessage("no such secret")));
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<ISecretManager>.Success(manager.Object)
                : GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));

        var connection = new Mock<IGenericConnection>();
        var factory = new Mock<IHttpConnectionFactory>();
        factory.Setup(f => f.RequiredSecrets(It.IsAny<HttpConnectionConfiguration>()))
            .Returns(GenericResult<(string?, string?, string?, string?)>.Success((null, null, "api-key", "Main")));
        factory.Setup(f => f.Create(It.IsAny<HttpConnectionConfiguration>(), It.IsAny<X509Certificate2?>(), It.IsAny<string?>(), "the-key"))
            .Returns(GenericResult<IGenericConnection>.Success(connection.Object));
        var subject = new HttpConnectionProvider(factory.Object, provider.Object, accessor);

        var result = await subject.Create(new HttpConnectionConfiguration { Name = "partner" }, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        accessor.Current.ShouldBeSameAs(caller.Object);
    }

    [Fact]
    [Trait("Category", "Security")]
    public async Task AManagerThePlatformDidNotStateIsRefusedAndNothingIsBuilt()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get("OtherTenant", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));
        var factory = new Mock<IHttpConnectionFactory>();
        factory.Setup(f => f.RequiredSecrets(It.IsAny<HttpConnectionConfiguration>()))
            .Returns(GenericResult<(string?, string?, string?, string?)>.Success((null, null, "api-key", "OtherTenant")));
        var subject = new HttpConnectionProvider(factory.Object, provider.Object, accessor);

        var result = await subject.Create(new HttpConnectionConfiguration { Name = "partner" }, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        factory.Verify(f => f.Create(It.IsAny<HttpConnectionConfiguration>(), It.IsAny<X509Certificate2?>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
        accessor.Current.ShouldBeSameAs(caller.Object);
    }
}
