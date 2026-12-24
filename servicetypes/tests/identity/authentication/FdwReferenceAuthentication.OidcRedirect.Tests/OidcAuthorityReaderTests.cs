using Fdw.Results;
using Fdw.Services.Authentication.Abstractions;

namespace FdwReferenceAuthentication.OidcRedirect.Tests;

/// <summary>
/// Covers what <see cref="OidcAuthorityReader"/> accepts as a usable authority row where the client
/// authentication type and its properties are concerned.
/// </summary>
public class OidcAuthorityReaderTests
{
    private static OidcAuthorityConfiguration Row(string type, IDictionary<string, string?>? properties = null)
        => new()
        {
            Name = "Entra",
            Issuer = "https://login.example/tenant/v2.0",
            AuthorizationEndpoint = "https://login.example/tenant/authorize",
            TokenEndpoint = "https://login.example/tenant/token",
            JwksUri = "https://login.example/tenant/keys",
            ClientId = "client-id",
            RedirectUri = "https://app.example/callback",
            RedirectAddressSource = "FixedAddress",
            Scopes = "openid,profile",
            SubjectClaim = "oid",
            ValidAudiences = "client-id",
            ValidAlgorithms = "RS256",
            AssertableMethods = "pwd",
            ClockSkewSeconds = 30,
            IsCurrent = true,
            ClientAuthenticationType = type,
            AdditionalProperties = properties ?? new Dictionary<string, string?>(),
        };

    private static OidcAuthorityReader Reader(OidcAuthorityConfiguration row)
    {
        var authorities = new Mock<IOidcAuthorityConfigurationProvider>();
        authorities.Setup(a => a.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IOidcAuthorityImplementationConfiguration>>.Success([row]));

        return new OidcAuthorityReader(authorities.Object);
    }

    private static Dictionary<string, string?> SecretProperties()
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["SecretManagerName"] = "MsSqlSecrets",
            ["SecretKeyName"] = "authentik-client",
        };

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task RefusesARowWhoseClientAuthenticationTypeIsUnknown()
    {
        var result = await Reader(Row("Certificate")).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task RefusesARowWithABlankClientAuthenticationTypeRatherThanAssumingAPublicClient()
    {
        var result = await Reader(Row(string.Empty)).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task RefusesAClientSecretRowMissingTheSecretKeyName()
    {
        var properties = SecretProperties();
        properties.Remove("SecretKeyName");

        var result = await Reader(Row("ClientSecret", properties)).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task RefusesAClientSecretRowMissingTheSecretManagerName()
    {
        var properties = SecretProperties();
        properties.Remove("SecretManagerName");

        var result = await Reader(Row("ClientSecret", properties)).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task AcceptsAPublicClientRowWithNoProperties()
    {
        var result = await Reader(Row("None")).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.ClientAuthenticationType.ShouldBe("None");
        result.Value!.ClientAuthenticationProperties.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task AcceptsAClientSecretRowAndCarriesItsProperties()
    {
        var result = await Reader(Row("ClientSecret", SecretProperties())).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.ClientAuthenticationType.ShouldBe("ClientSecret");
        result.Value!.ClientAuthenticationProperties["SecretManagerName"].ShouldBe("MsSqlSecrets");
        result.Value!.ClientAuthenticationProperties["SecretKeyName"].ShouldBe("authentik-client");
    }

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "Authentication")]
    public async Task ReturnsACopyOfThePropertiesThatLaterChangesToTheRowDoNotReach()
    {
        var properties = SecretProperties();
        var result = await Reader(Row("ClientSecret", properties)).Get(TestContext.Current.CancellationToken);

        properties["SecretKeyName"] = "changed";

        result.Value!.ClientAuthenticationProperties["SecretKeyName"].ShouldBe("authentik-client");
    }

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "Authentication")]
    public async Task ReadsThePropertyKeysWithoutRegardToCase()
    {
        var properties = new Dictionary<string, string?>
        {
            ["secretmanagername"] = "MsSqlSecrets",
            ["secretkeyname"] = "authentik-client",
        };

        var result = await Reader(Row("ClientSecret", properties)).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.ClientAuthenticationProperties["SecretKeyName"].ShouldBe("authentik-client");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task ARequestHostRowReadsToItsCallbackPathAndListedOrigins()
    {
        var row = Row("None");
        row.RedirectAddressSource = "RequestHost";
        row.RedirectUri = "/api/v1/auth/oidc/callback";
        row.AllowedRedirectOrigins = "https://app.example, https://app-staging.example";

        var result = await Reader(row).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.RedirectAddressSource.ShouldBe("RequestHost");
        result.Value!.RedirectUri.IsAbsoluteUri.ShouldBeFalse();
        result.Value!.AllowedRedirectOrigins.Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task ARequestHostRowThatKeepsItsAbsoluteRedirectUriReadsToItsPath()
    {
        // The row A/B slots share: RedirectUri stays absolute, as a build from before FDW-5730 reads it
        // (this reader's line 102 before FDW-5730: Uri.TryCreate(row.RedirectUri, UriKind.Absolute)); this build keeps the path.
        var row = Row("None");
        row.RedirectAddressSource = "RequestHost";
        row.AllowedRedirectOrigins = "https://app.example, https://app-staging.example";

        var result = await Reader(row).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.RedirectUri.ShouldBe(new Uri("/callback", UriKind.Relative));
        row.RedirectUri.ShouldBe("https://app.example/callback");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task RefusesARowThatDoesNotSayWhereItsCallbackAddressComesFrom()
    {
        var row = Row("None");
        row.RedirectAddressSource = string.Empty;

        var result = await Reader(row).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages[0].Code.ShouldBe("AUTHENTICATION-61012");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task ARequestHostRowThatStatesPlaceholdersReadsTheOriginsTheHostFillsIn()
    {
        Environment.SetEnvironmentVariable("FDW5847_OIDC_LIVE", "app.example");
        Environment.SetEnvironmentVariable("FDW5847_OIDC_STANDBY", "app-staging.example");
        try
        {
            var row = Row("None");
            row.RedirectAddressSource = "RequestHost";
            row.RedirectUri = "/api/v1/auth/oidc/callback";
            row.AllowedRedirectOrigins = "https://${FDW5847_OIDC_LIVE}, https://${FDW5847_OIDC_STANDBY}";

            var result = await Reader(row).Get(TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.AllowedRedirectOrigins.Select(origin => origin.Host).ShouldBe(["app.example", "app-staging.example"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FDW5847_OIDC_LIVE", null);
            Environment.SetEnvironmentVariable("FDW5847_OIDC_STANDBY", null);
        }
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Authentication")]
    public async Task ARequestHostRowWhosePlaceholderHasNoValueIsRefusedNamingTheRowAndTheKey()
    {
        var row = Row("None");
        row.RedirectAddressSource = "RequestHost";
        row.RedirectUri = "/api/v1/auth/oidc/callback";
        row.AllowedRedirectOrigins = "https://${FDW5847_OIDC_NEVER_SET}";

        var result = await Reader(row).Get(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages[0].Code.ShouldBe("DATA-61161");
        result.Messages[0].Message.ShouldContain("Entra");
        result.Messages[0].Message.ShouldContain("FDW5847_OIDC_NEVER_SET");
    }
}
