using System.Collections.Generic;
using System.Linq;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.PostgreSql.Authentication.Types;
using Fdw.Services.Connections.PostgreSql.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace FdwReferenceConnections.PostgreSql.Tests;

/// <summary>
/// The connection string a PostgreSQL connection is opened with is built through the builder's typed properties, which quote each value, and the check
/// that decides whether a connection acts as the host reads that final string. These tests state each value as data; their names and comments say only
/// "a value that carries a second setting".
/// </summary>
public sealed class PostgreSqlConnectionStringTests
{
    private static PostgreSqlConnectionConfiguration Configured(string host, string? database, string? applicationName, string authenticationType)
        => new()
        {
            Name = "Warehouse",
            Host = host,
            Port = 5432,
            Database = database ?? string.Empty,
            ApplicationName = applicationName,
            DefaultSchema = "public",
            AuthenticationType = authenticationType,
        };

    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] pairs)
        => pairs.ToDictionary(pair => pair.Key, pair => pair.Value, System.StringComparer.OrdinalIgnoreCase);

    public static TheoryData<string> ValuesThatCarryASecondSetting() => new()
    {
        "name;Integrated Security=true",
        "name;Passfile=other",
        "name=other",
        "name\"quoted",
        "name'quoted",
        "name;",
    };

    [Theory]
    [MemberData(nameof(ValuesThatCarryASecondSetting))]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void HostDatabaseApplicationNameLoginAndPasswordParseBackAsExactlyTheirValues(string value)
    {
        var identity = PostgreSqlConnectionString.Identity(
            Configured(value, value, value, "Password"), new PasswordPostgreSqlAuthentication(),
            Values(("Username", "testuser"), ("SecretKeyName", "db-password")), value + "pw", NullLogger.Instance);

        identity.IsSuccess.ShouldBeTrue();
        var parsed = new NpgsqlConnectionStringBuilder(identity.Value!.ConnectionString);
        parsed.Host.ShouldBe(value);
        parsed.Database.ShouldBe(value);
        parsed.ApplicationName.ShouldBe(value);
        parsed.Username.ShouldBe("testuser");
        parsed.Password.ShouldBe(value + "pw");
        parsed.Passfile.ShouldBeNull();
        PostgreSqlConnectionString.ActsAsHost(identity.Value).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(ValuesThatCarryASecondSetting))]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ALoginThatCarriesASecondSettingIsRefusedBeforeAnythingIsBuiltAndTheRefusalHoldsNoValue(string value)
    {
        var configuration = Configured("localhost", null, null, "Password");
        configuration.AdditionalProperties["Username"] = value;

        var identity = PostgreSqlConnectionString.Identity(
            configuration, new PasswordPostgreSqlAuthentication(), Values(("Username", value)), null, NullLogger.Instance);
        var answer = new PostgreSqlConnectionType().UsesHostIdentity(configuration, NullLogger.Instance);

        identity.IsFailure.ShouldBeTrue();
        identity.Code.ShouldBeSameAs(PostgreSqlResultCodes.ByName("AuthenticationValidationFailed"));
        answer.IsFailure.ShouldBeTrue();
        answer.Code.ShouldBeSameAs(PostgreSqlResultCodes.ByName("AuthenticationValidationFailed"));
        string.Join("|", identity.Messages.Concat(answer.Messages).Select(message => message.Message)).ShouldNotContain(value);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void APasswordLoginConnectionWithAPlainNameDoesNotActAsTheHost()
    {
        var configuration = Configured("localhost", "warehouse", null, "Password");
        configuration.AdditionalProperties["Username"] = "testuser";

        var answer = new PostgreSqlConnectionType().UsesHostIdentity(configuration, NullLogger.Instance);

        answer.IsSuccess.ShouldBeTrue();
        answer.Value.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void TheCheckReadsTheFinalStringWhateverTheMethodSays()
    {
        var passfile = new NpgsqlConnectionStringBuilder { Host = "localhost", Username = "testuser", Passfile = "a-file" };
        var certificate = new NpgsqlConnectionStringBuilder { Host = "localhost", Username = "testuser", SslCertificate = "a-file" };
        var rootCertificate = new NpgsqlConnectionStringBuilder { Host = "localhost", Username = "testuser", RootCertificate = "a-file" };
        var noUser = new NpgsqlConnectionStringBuilder { Host = "localhost" };
        var password = new NpgsqlConnectionStringBuilder { Host = "localhost", Username = "testuser", Password = "pw" };

        PostgreSqlConnectionString.ActsAsHost(passfile).ShouldBeTrue();
        PostgreSqlConnectionString.ActsAsHost(certificate).ShouldBeTrue();
        PostgreSqlConnectionString.ActsAsHost(rootCertificate).ShouldBeTrue();
        PostgreSqlConnectionString.ActsAsHost(noUser).ShouldBeTrue();
        PostgreSqlConnectionString.ActsAsHost(password).ShouldBeFalse();
    }
}
