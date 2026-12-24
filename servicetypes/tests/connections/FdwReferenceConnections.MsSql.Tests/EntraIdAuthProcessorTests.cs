using Fdw.Results;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.MsSql.Authentication.Types;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

[Collection(nameof(MsSqlTestCollection))]
public class EntraIdAuthProcessorTests
{
    private static IReadOnlyDictionary<string, string?> Kvp(params (string Key, string? Value)[] pairs)
    {
        var dict = new Dictionary<string, string?>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var p in pairs) dict[p.Key] = p.Value;
        return dict;
    }

    private static (IGenericResult Result, SqlConnectionStringBuilder Builder) Apply(IReadOnlyDictionary<string, string?> values, string? password)
    {
        var builder = new SqlConnectionStringBuilder();
        return (new EntraIdConfiguration().ApplyAuthentication(builder, values, password, NullLogger.Instance), builder);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithDefaultModeSetsActiveDirectoryDefault()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "Default")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryDefault);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithNoAzureAdModeUsesSqlClientDefault()
    {
        // No mode is SqlClient's own default mode, "Active Directory Default" (FDW-3580).
        var (result, builder) = Apply(Kvp(), null);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryDefault);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithUnknownAzureAdModeIsRefused()
    {
        // A mode SqlClient does not take is refused, never read as the default (FDW-3580).
        var (result, builder) = Apply(Kvp(("AzureAdMode", "Kerberos")), null);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateRefusesAnUnknownAzureAdMode()
    {
        var auth = new EntraIdConfiguration();

        auth.Validate(Kvp(("AzureAdMode", "Kerberos")), NullLogger.Instance).IsSuccess.ShouldBeFalse();
        auth.Validate(Kvp(("AzureAdMode", "ManagedIdentity")), NullLogger.Instance).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithServicePrincipalModeSetsClientIdAndSecret()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ServicePrincipal"), ("ClientId", "my-client-id")), "my-secret");

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal);
        builder.UserID.ShouldBe("my-client-id");
        builder.Password.ShouldBe("my-secret");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithSpnModeSetsServicePrincipal()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "SPN"), ("ClientId", "spn-client")), "spn-secret");

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithServicePrincipalWithoutPasswordOmitsPassword()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ServicePrincipal"), ("ClientId", "my-client-id")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.ConnectionString.ShouldNotContain("Password", Case.Insensitive);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithServicePrincipalWithoutClientIdOmitsUserId()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ServicePrincipal")), "secret");

        result.IsSuccess.ShouldBeTrue();
        builder.ConnectionString.ShouldNotContain("User ID", Case.Insensitive);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithInteractiveModeSetsActiveDirectoryInteractive()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "Interactive")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryInteractive);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithManagedIdentityModeSetsActiveDirectoryManagedIdentity()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ManagedIdentity")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationWithMsiModeSetsActiveDirectoryManagedIdentity()
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "MSI")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity);
    }

    [Theory]
    [InlineData("client;Integrated Security=True")]
    [InlineData("client=other")]
    [InlineData("client\"quoted")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void AClientIdThatCarriesASecondSettingIsRefusedAndNothingIsSet(string clientId)
    {
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ServicePrincipal"), ("ClientId", clientId)), "my-secret");

        result.IsSuccess.ShouldBeFalse();
        result.Code.ShouldBeSameAs(Fdw.Services.Connections.MsSql.Results.MsSqlResultCodes.ByName("AuthenticationValidationFailed"));
        builder.ConnectionString.ShouldBeEmpty();
        string.Join("|", result.Messages.Select(message => message.Message)).ShouldNotContain(clientId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ASecretThatCarriesSyntaxIsQuotedAndParsesBackAsOneValue()
    {
        const string secret = "se;cr=et\"it's";
        var (result, builder) = Apply(Kvp(("AzureAdMode", "ServicePrincipal"), ("ClientId", "my-client-id")), secret);

        result.IsSuccess.ShouldBeTrue();
        var parsed = new SqlConnectionStringBuilder(builder.ConnectionString);
        parsed.Password.ShouldBe(secret);
        parsed.IntegratedSecurity.ShouldBeFalse();
        parsed.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryServicePrincipal);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateAlwaysSucceeds()
    {
        var auth = new EntraIdConfiguration();
        var result = auth.Validate(Kvp(), NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequiredPropertiesIsEmpty()
    {
        var type = MsSqlAuthenticationTypes.EntraId;
        type.RequiredProperties.ShouldBeEmpty();
    }
}
