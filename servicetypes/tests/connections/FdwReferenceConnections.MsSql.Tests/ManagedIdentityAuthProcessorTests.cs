using Fdw.Results;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.MsSql.Authentication.Types;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

[Collection(nameof(MsSqlTestCollection))]
public class ManagedIdentityAuthProcessorTests
{
    private static IReadOnlyDictionary<string, string?> EmptyKvp { get; }
        = new Dictionary<string, string?>(System.StringComparer.OrdinalIgnoreCase);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsActiveDirectoryDefault()
    {
        var builder = new SqlConnectionStringBuilder();
        var result = new ManagedIdentityConfiguration().ApplyAuthentication(builder, EmptyKvp, null, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
        builder.Authentication.ShouldBe(SqlAuthenticationMethod.ActiveDirectoryDefault);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsNoPasswordOrUserId()
    {
        var builder = new SqlConnectionStringBuilder();
        var result = new ManagedIdentityConfiguration().ApplyAuthentication(builder, EmptyKvp, null, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
        builder.ConnectionString.ShouldNotContain("User ID", Case.Insensitive);
        builder.ConnectionString.ShouldNotContain("Password", Case.Insensitive);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateAlwaysSucceeds()
    {
        var auth = new ManagedIdentityConfiguration();
        var result = auth.Validate(EmptyKvp, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequiredPropertiesIsEmpty()
    {
        var type = MsSqlAuthenticationTypes.ManagedIdentity;
        type.RequiredProperties.ShouldBeEmpty();
    }
}
