using System.Collections.Generic;
using System.Linq;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Connections.MsSql.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// The connection string a SQL Server connection is opened with is built through the builder's typed properties, which quote each value, and the check
/// that decides whether a connection acts as the host reads that final string. These tests state each value as data; their names and comments say only
/// "a value that carries a second setting".
/// </summary>
public class MsSqlConnectionStringTests
{
    private static MsSqlConnectionConfiguration Configured(string server, string? database, string? applicationName, string authenticationType)
        => new()
        {
            Port = 1433,
            Encrypt = true,
            EnableConnectionPooling = true,
            MaxPoolSize = 100,
            Server = server,
            Database = database ?? string.Empty,
            ApplicationName = applicationName,
            DefaultSchema = "dbo",
            MaxSerialInsert = 1000,
            CommandTimeoutSeconds = 30,
            Name = "Warehouse",
            AuthenticationType = authenticationType,
        };

    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] pairs)
        => pairs.ToDictionary(pair => pair.Key, pair => pair.Value, System.StringComparer.OrdinalIgnoreCase);

    public static TheoryData<string> ValuesThatCarryASecondSetting() => new()
    {
        "name;Integrated Security=True",
        "name;Authentication=Active Directory Default",
        "name=other",
        "name\"quoted",
        "name'quoted",
        "name;",
    };

    [Theory]
    [MemberData(nameof(ValuesThatCarryASecondSetting))]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ServerDatabaseApplicationNameLoginAndPasswordParseBackAsExactlyTheirValues(string value)
    {
        var configuration = Configured(value, value, value, "SqlAuth");

        var identity = MsSqlConnectionString.Identity(
            configuration, MsSqlAuthenticationTypes.SqlAuth, Values(("Username", "testuser"), ("SecretKeyName", "db-password")), value + "pw", NullLogger.Instance);

        identity.IsSuccess.ShouldBeTrue();
        var parsed = new SqlConnectionStringBuilder(identity.Value!.ConnectionString);
        parsed.DataSource.ShouldBe(value);
        parsed.InitialCatalog.ShouldBe(value);
        parsed.ApplicationName.ShouldBe(value);
        parsed.UserID.ShouldBe("testuser");
        parsed.Password.ShouldBe(value + "pw");
        parsed.IntegratedSecurity.ShouldBeFalse();
        parsed.Authentication.ShouldBe(SqlAuthenticationMethod.NotSpecified);
        new System.Data.Common.DbConnectionStringBuilder { ConnectionString = identity.Value!.ConnectionString }.Count.ShouldBe(5);
        MsSqlConnectionString.ActsAsHost(identity.Value).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(ValuesThatCarryASecondSetting))]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ALoginThatCarriesASecondSettingIsRefusedBeforeAnythingIsBuiltAndTheRefusalHoldsNoValue(string value)
    {
        var configuration = Configured("localhost", null, null, "SqlAuth");
        configuration.AdditionalProperties["Username"] = value;

        var identity = MsSqlConnectionString.Identity(
            configuration, MsSqlAuthenticationTypes.SqlAuth, Values(("Username", value)), null, NullLogger.Instance);
        var answer = new MsSqlConnectionType().UsesHostIdentity(configuration, NullLogger.Instance);

        identity.IsFailure.ShouldBeTrue();
        identity.Code.ShouldBeSameAs(MsSqlResultCodes.ByName("AuthenticationValidationFailed"));
        answer.IsFailure.ShouldBeTrue();
        answer.Code.ShouldBeSameAs(MsSqlResultCodes.ByName("AuthenticationValidationFailed"));
        string.Join("|", identity.Messages.Concat(answer.Messages).Select(message => message.Message)).ShouldNotContain(value);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ASqlLoginConnectionWithAPlainNameDoesNotActAsTheHost()
    {
        var configuration = Configured("localhost", "Warehouse", null, "SqlAuth");
        configuration.AdditionalProperties["Username"] = "testuser";

        var answer = new MsSqlConnectionType().UsesHostIdentity(configuration, NullLogger.Instance);

        answer.IsSuccess.ShouldBeTrue();
        answer.Value.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void TheCheckReadsTheFinalStringWhateverTheMethodSays()
    {
        var integrated = new SqlConnectionStringBuilder { DataSource = "localhost", IntegratedSecurity = true };
        var trusted = new SqlConnectionStringBuilder("Data Source=localhost;Trusted_Connection=yes");
        var borrowed = new SqlConnectionStringBuilder { DataSource = "localhost", Authentication = SqlAuthenticationMethod.ActiveDirectoryIntegrated };
        var password = new SqlConnectionStringBuilder { DataSource = "localhost", UserID = "testuser", Password = "pw" };
        var principal = new SqlConnectionStringBuilder { DataSource = "localhost", Authentication = SqlAuthenticationMethod.ActiveDirectoryServicePrincipal, UserID = "client", Password = "pw" };

        MsSqlConnectionString.ActsAsHost(integrated).ShouldBeTrue();
        MsSqlConnectionString.ActsAsHost(trusted).ShouldBeTrue();
        MsSqlConnectionString.ActsAsHost(borrowed).ShouldBeTrue();
        MsSqlConnectionString.ActsAsHost(password).ShouldBeFalse();
        MsSqlConnectionString.ActsAsHost(principal).ShouldBeFalse();
    }
}
