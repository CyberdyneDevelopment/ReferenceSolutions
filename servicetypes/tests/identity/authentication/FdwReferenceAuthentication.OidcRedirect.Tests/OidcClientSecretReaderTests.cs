using System.Threading;
using System.Threading.Tasks;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceAuthentication.OidcRedirect.Registration;

namespace FdwReferenceAuthentication.OidcRedirect.Tests;

/// <summary>
/// FDW-9246: the client secret an authority row names is looked up and read in the platform's scope, so it resolves in a tenant's sign-in; a manager the platform did not state is refused, and the caller's
/// own session is back after each.
/// </summary>
public sealed class OidcClientSecretReaderTests
{
    private static (AuthenticationContextAccessor Accessor, Mock<IAuthenticationContext> Caller, OidcClientSecretReader Reader) Arrange()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;

        // The row policy answers a manager and a secret of the system tenant to the system context only.
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<SecretValue>.Success(new SecretValue("client-secret", "the-secret"))
                : GenericResult<SecretValue>.Failure(new GenericMessage("no such secret")));
        var provider = new Mock<ISecretManagerProvider>();
        provider.Setup(p => p.Get("Platform", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => accessor.Current?.IsSystemContext == true
                ? GenericResult<ISecretManager>.Success(manager.Object)
                : GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));
        provider.Setup(p => p.Get("OtherTenant", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Failure(new GenericMessage("no such manager")));
        return (accessor, caller, new OidcClientSecretReader(provider.Object, accessor));
    }

    [Fact]
    [Trait("Category", "Security")]
    public async Task APlatformStatedClientSecretIsReadInThePlatformsScopeAndTheCallersSessionIsBackAfter()
    {
        var (accessor, caller, reader) = Arrange();

        var read = await reader.Read("Platform", "client-secret", TestContext.Current.CancellationToken);

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        using var value = read.Value;
        value!.GetStringValue().ShouldBe("the-secret");
        accessor.Current.ShouldBeSameAs(caller.Object);
        accessor.Current!.IsSystemContext.ShouldBeFalse("no system context is left open after the read");
    }

    [Fact]
    [Trait("Category", "Security")]
    public async Task AManagerThePlatformDidNotStateIsRefusedAndTheCallersSessionIsBack()
    {
        var (accessor, caller, reader) = Arrange();

        var read = await reader.Read("OtherTenant", "client-secret", TestContext.Current.CancellationToken);

        read.IsFailure.ShouldBeTrue();
        accessor.Current.ShouldBeSameAs(caller.Object);
    }
}
