using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.DataVault;
using Fdw.Services.DataVault.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceConnections.MsSql.DataVault.Registration;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// FDW-9877: the data vault is platform infrastructure, so its pepper reference is read whether or not a row says who stated it.
/// </summary>
public sealed class CredentialVaultProviderAttestationTests
{
    private static SqlDataVaultConfiguration Row(Guid? statedBy) => new()
    {
        Id = Guid.NewGuid(),
        ConnectionName = "AuthDb",
        SecretManagerName = "MsSqlSecrets",
        PepperSecretName = "CredentialPepper",
        SecretReferenceStatedBy = statedBy,
    };

    private static (CredentialVaultProvider Subject, Mock<ICredentialVaultFactory> Factory, Mock<IDeclaredConnectionProvider> Connections, Mock<ISecretManagerProvider> Managers) Arrange()
    {
        var factory = new Mock<ICredentialVaultFactory>();
        var connections = new Mock<IDeclaredConnectionProvider>();
        var managers = new Mock<ISecretManagerProvider>();
        var subject = new CredentialVaultProvider(factory.Object, connections.Object, managers.Object, new AuthenticationContextAccessor());
        return (subject, factory, connections, managers);
    }

    [Theory]
    [Trait("Category", "Security")]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("01a0ff34-a380-7f24-b58f-479e8b640b59")]
    public async Task ThePepperIsReadAndTheVaultIsBuiltWhoeverTheRowSaysStatedIt(string? statedBy)
    {
        var (subject, factory, connections, managers) = Arrange();
        var connection = new Mock<IDataConnection>().Object;
        var vault = new Mock<IDataVault>().Object;
        connections.Setup(c => c.Get("AuthDb", It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IDataConnection>.Success(connection));
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<SecretValue>.Success(new SecretValue("CredentialPepper", "the-pepper")));
        managers.Setup(m => m.Get("MsSqlSecrets", It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<ISecretManager>.Success(manager.Object));
        factory.Setup(f => f.Create(It.IsAny<SqlDataVaultConfiguration>(), connection, It.IsAny<byte[]>())).Returns(GenericResult<IDataVault>.Success(vault));

        var result = await subject.Create(Row(statedBy is null ? null : Guid.Parse(statedBy)), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldBeSameAs(vault);
    }
}
