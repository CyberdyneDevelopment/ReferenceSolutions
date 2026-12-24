using Fdw.Results;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.MsSql.Authentication.Types;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// Tests for <see cref="SqlAuthConfiguration"/>.
/// </summary>
[Collection(nameof(MsSqlTestCollection))]
public class SqlAuthProcessorTests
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
        return (new SqlAuthConfiguration().ApplyAuthentication(builder, values, password, NullLogger.Instance), builder);
    }

    private static string Everything(IGenericResult result)
        => string.Join("|", result.Messages.Select(message => message.Message));

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void TypeIsAccessibleViaStaticProperty()
    {
        var type = MsSqlAuthenticationTypes.SqlAuth;

        type.ShouldNotBeNull();
        type.Name.ShouldBe("SqlAuth");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsUserIdAndPassword()
    {
        var (result, builder) = Apply(Kvp(("Username", "testuser"), ("SecretKeyName", "db-password")), "test-password-123");

        result.IsSuccess.ShouldBeTrue();
        builder.UserID.ShouldBe("testuser");
        builder.Password.ShouldBe("test-password-123");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsUserIdWithoutPasswordWhenPasswordNotResolved()
    {
        var (result, builder) = Apply(Kvp(("Username", "testuser"), ("SecretKeyName", "db-password")), null);

        result.IsSuccess.ShouldBeTrue();
        builder.UserID.ShouldBe("testuser");
        builder.ConnectionString.ShouldNotContain("Password", Case.Insensitive);
    }

    [Theory]
    [InlineData("login;Integrated Security=True")]
    [InlineData("login;Authentication=Active Directory Default")]
    [InlineData("login=other")]
    [InlineData("login\"quoted")]
    [InlineData("login'quoted")]
    [InlineData("login\nnext")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ANameThatCarriesASecondSettingIsRefusedAndNothingIsSet(string name)
    {
        var (result, builder) = Apply(Kvp(("Username", name), ("SecretKeyName", "db-password")), "test-password-123");

        result.IsSuccess.ShouldBeFalse();
        result.Code.ShouldBeSameAs(Fdw.Services.Connections.MsSql.Results.MsSqlResultCodes.ByName("AuthenticationValidationFailed"));
        builder.ConnectionString.ShouldBeEmpty();
        Everything(result).ShouldNotContain(name);
    }

    [Theory]
    [InlineData("login;Integrated Security=True")]
    [InlineData("login=other")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ValidateAndValidateNamesRefuseANameThatCarriesASecondSettingWithoutRepeatingIt(string name)
    {
        var auth = new SqlAuthConfiguration();
        var values = Kvp(("Username", name), ("SecretKeyName", "db-password"));

        var validation = auth.Validate(values, NullLogger.Instance);
        var names = auth.ValidateNames(values, NullLogger.Instance);

        validation.IsSuccess.ShouldBeFalse();
        names.IsSuccess.ShouldBeFalse();
        Everything(validation).ShouldNotContain(name);
        Everything(names).ShouldNotContain(name);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void APasswordThatCarriesSyntaxIsQuotedAndParsesBackAsOneValue()
    {
        const string password = "pa;ss=word\"it's";
        var (result, builder) = Apply(Kvp(("Username", "testuser"), ("SecretKeyName", "db-password")), password);

        result.IsSuccess.ShouldBeTrue();
        var parsed = new SqlConnectionStringBuilder(builder.ConnectionString);
        parsed.Password.ShouldBe(password);
        parsed.UserID.ShouldBe("testuser");
        parsed.IntegratedSecurity.ShouldBeFalse();
        parsed.Authentication.ShouldBe(SqlAuthenticationMethod.NotSpecified);
        new System.Data.Common.DbConnectionStringBuilder { ConnectionString = builder.ConnectionString }.Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateFailsWhenUsernameIsMissing()
    {
        var auth = new SqlAuthConfiguration();
        var result = auth.Validate(Kvp(("SecretKeyName", "db-password")), NullLogger.Instance);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage!.ShouldContain("Username is required");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateFailsWhenSecretKeyNameIsMissing()
    {
        var auth = new SqlAuthConfiguration();
        var result = auth.Validate(Kvp(("Username", "testuser")), NullLogger.Instance);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage.ShouldNotBeNull();
        result.CurrentMessage.ShouldContain("SecretKeyName is required");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateSucceedsWhenAllRequiredPropertiesPresent()
    {
        var auth = new SqlAuthConfiguration();
        var result = auth.Validate(Kvp(("Username", "testuser"), ("SecretKeyName", "db-password")), NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequiredPropertiesContainsUsername()
    {
        var type = MsSqlAuthenticationTypes.SqlAuth;

        type.RequiredProperties.ShouldContain("Username");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequiredPropertiesContainsSecretKeyName()
    {
        var type = MsSqlAuthenticationTypes.SqlAuth;

        type.RequiredProperties.ShouldContain("SecretKeyName");
    }
}
