using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Hosts.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceHosts.SqlServerEndpoint.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceHosts.SqlServerEndpoint.Tests;

/// <summary>
/// FDW-9246: the secret manager the host's row names is a stored reference, looked up in the platform's scope; the caller's own session is back after it.
/// </summary>
public sealed class SqlServerEndpointOptionsSourceScopeTests
{
    private const string Row = "ReferenceSqlEndpoint";

    private static SqlServerEndpointHostConfiguration ValidRow() => new()
    {
        Name = Row,
        ListenAddress = "127.0.0.1",
        Port = 1433,
        PortSource = "OwnPort",
        ServerName = "reference",
        ProductVersion = "16.0.4135.4",
        Edition = "Standard Edition (64-bit)",
        EngineEdition = 2,
        Collation = "SQL_Latin1_General_CP1_CI_AS",
        Language = "us_english",
        DatabaseName = "reference",
        LoginFlowName = "Password",
        SecretManagerName = "Main",
        CertificateSecretName = "tds-certificate",
        CertificatePasswordSecretName = "tds-certificate-password",
        MaximumMessageBytes = 4194304,
        MaximumConnections = 32,
        LoginTimeoutSeconds = 30,
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task TheManagerAndTheSecretsTheRowNamesAreReadInThePlatformsScopeAndTheCallersSessionIsBackAfter()
    {
        var accessor = new AuthenticationContextAccessor();
        var caller = new Mock<IAuthenticationContext>();
        caller.SetupGet(c => c.IsSystemContext).Returns(false);
        accessor.Current = caller.Object;
        var sawSystem = false;
        var sawSystemOnRead = false;

        var rows = new Mock<ISqlServerEndpointConfigurationProvider>();
        rows.Setup(p => p.Get(Row, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISqlServerEndpointImplementationConfiguration>.Success(ValidRow()));
        // The row policy answers a manager of the system tenant to the system context only.
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                sawSystemOnRead = accessor.Current?.IsSystemContext == true;
                return GenericResult<SecretValue>.Failure(new GenericMessage("the read stops here"));
            });
        var secrets = new Mock<ISecretManagerProvider>();
        secrets.Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                sawSystem = accessor.Current?.IsSystemContext == true;
                return GenericResult<ISecretManager>.Success(manager.Object);
            });
        var source = new SqlServerEndpointOptionsSource(rows.Object, secrets.Object, accessor, Row, NullLogger<SqlServerEndpointOptionsSource>.Instance);

        var result = await source.Read(TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        sawSystem.ShouldBeTrue("the lookup of the manager the row names runs in the platform's scope");
        sawSystemOnRead.ShouldBeTrue("the read of the certificate the row names runs in the platform's scope");
        accessor.Current.ShouldBeSameAs(caller.Object);
    }
}
