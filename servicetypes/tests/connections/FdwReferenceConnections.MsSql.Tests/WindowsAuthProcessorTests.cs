using Fdw.Results;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.MsSql.Authentication.Types;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

[Collection(nameof(MsSqlTestCollection))]
public class WindowsAuthProcessorTests
{
    private static IReadOnlyDictionary<string, string?> EmptyKvp { get; }
        = new Dictionary<string, string?>(System.StringComparer.OrdinalIgnoreCase);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void TypeIsAccessibleViaStaticProperty()
    {
        var type = MsSqlAuthenticationTypes.WindowsAuth;

        type.ShouldNotBeNull();
        type.Name.ShouldBe("WindowsAuth");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsIntegratedSecurity()
    {
        var builder = new SqlConnectionStringBuilder();
        var result = new WindowsAuthConfiguration().ApplyAuthentication(builder, EmptyKvp, null, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
        builder.IntegratedSecurity.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ApplyAuthenticationSetsNoPasswordOrUserId()
    {
        var builder = new SqlConnectionStringBuilder();
        var result = new WindowsAuthConfiguration().ApplyAuthentication(builder, EmptyKvp, null, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
        builder.ConnectionString.ShouldNotContain("Password", Case.Insensitive);
        builder.ConnectionString.ShouldNotContain("User ID", Case.Insensitive);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ValidateAlwaysSucceeds()
    {
        var auth = new WindowsAuthConfiguration();
        var result = auth.Validate(EmptyKvp, NullLogger.Instance);

        result.IsSuccess.ShouldBeTrue();
    }
}
