using FdwReferenceAuthentication.OidcRedirect.Authentication;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceAuthentication.OidcRedirect.Tests;

/// <summary>
/// Covers the client authentication types an OIDC authority row chooses between: None (a public
/// client) and ClientSecret (a confidential client).
/// </summary>
public class OidcClientAuthenticationTypesTests
{
    private static Dictionary<string, string?> Properties(params (string Key, string? Value)[] pairs)
        => pairs.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void ByNameReturnsTheEmptySentinelForAnUnknownName()
    {
        OidcClientAuthenticationTypes.ByName("Certificate").IsEmpty.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "Authentication")]
    public void KnownNamesListsBothTypes()
    {
        var names = OidcClientAuthenticationTypes.KnownNames();

        names.ShouldContain("None");
        names.ShouldContain("ClientSecret");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void NoneValidatesWithNoProperties()
    {
        OidcClientAuthenticationTypes.ByName("None").Validate(Properties(), NullLogger.Instance).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void NoneRequiresNoSecret()
    {
        var required = OidcClientAuthenticationTypes.ByName("None").RequiredSecret(Properties(), NullLogger.Instance);

        required.IsSuccess.ShouldBeTrue();
        required.Value.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void ClientSecretValidatesWhenBothPropertiesAreSet()
    {
        var values = Properties(("SecretManagerName", "MsSqlSecrets"), ("SecretKeyName", "authentik-client"));

        OidcClientAuthenticationTypes.ByName("ClientSecret").Validate(values, NullLogger.Instance).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    [InlineData(null, "authentik-client")]
    [InlineData("", "authentik-client")]
    [InlineData("  ", "authentik-client")]
    [InlineData("MsSqlSecrets", null)]
    [InlineData("MsSqlSecrets", "")]
    [InlineData("MsSqlSecrets", "  ")]
    [InlineData(null, null)]
    public void ClientSecretFailsValidationWhenEitherPropertyIsBlank(string? manager, string? key)
    {
        var values = Properties(("SecretManagerName", manager), ("SecretKeyName", key));

        OidcClientAuthenticationTypes.ByName("ClientSecret").Validate(values, NullLogger.Instance).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void ClientSecretFailsValidationWhenThePropertiesAreAbsent()
    {
        OidcClientAuthenticationTypes.ByName("ClientSecret").Validate(Properties(), NullLogger.Instance).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void ClientSecretNamesTheManagerAndKeyItDeclared()
    {
        var values = Properties(("SecretManagerName", "MsSqlSecrets"), ("SecretKeyName", "authentik-client"));

        var required = OidcClientAuthenticationTypes.ByName("ClientSecret").RequiredSecret(values, NullLogger.Instance);

        required.IsSuccess.ShouldBeTrue();
        required.Value.ManagerName.ShouldBe("MsSqlSecrets");
        required.Value.KeyName.ShouldBe("authentik-client");
        required.Value.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public void ClientSecretFailsToNameASecretWhenAPropertyIsMissing()
    {
        var values = Properties(("SecretKeyName", "authentik-client"));

        OidcClientAuthenticationTypes.ByName("ClientSecret").RequiredSecret(values, NullLogger.Instance).IsSuccess.ShouldBeFalse();
    }
}
