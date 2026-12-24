using System.Linq;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Logging;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.PostgreSql;
using FdwReferenceConnections.MsSql;
using FdwReferenceConnections.PostgreSql;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Script.Tests;

/// <summary>
/// SQL Server and PostgreSQL stream a script (FDW-4903). A Stream command reaches the connection's streamed read, which opens the
/// connection the way a read does: with no server to reach, it fails with the same connection failure a read of the same script
/// fails with. It is never refused as a command the connection does not route (StreamNotRouted) or has no reading for (NotRead).
/// Codes are compared, never message text.
/// </summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class ScriptStreamRoutingTests
{
    private static readonly string StreamNotRouted = ScriptedCommandsLog.StreamNotRouted(NullLogger.Instance).Code.ShouldNotBeNull();

    private static readonly string NotRead = ScriptedCommandsLog.NotRead(NullLogger.Instance, "Stream").Code.ShouldNotBeNull();

    private static IScriptedDataConnection UnreachableSqlServer()
    {
        var created = new MsSqlConnectionFactory(NullLogger<MsSqlConnectionFactory>.Instance, NullLogger<MsSqlConnection>.Instance) { DefaultMaxParametersBeforeTempTable = 50, DefaultProbeTimeoutSeconds = 5, DefaultSessionContextApplyTimeoutSeconds = 5, DefaultBulkCopyBatchSize = 1000, DefaultBulkCopyTimeoutSeconds = 300, DefaultBulkCopyTableLock = false }
            .Create(
                new MsSqlConnectionConfiguration
                {
                    Port = 1,
                    Encrypt = true,
                    EnableConnectionPooling = true,
                    MaxPoolSize = 100,
                    DefaultSchema = "dbo",
                    MaxSerialInsert = 1000,
                    CommandTimeoutSeconds = 5,
                    ConnectionTimeoutSeconds = 1,
                    Name = "Unreachable",
                    Server = "127.0.0.1",
                    Database = "TestDb",
                    AuthenticationType = "WindowsAuth",
                },
                resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        return new MsSqlScriptConnection(created.Value.ShouldBeOfType<MsSqlConnection>());
    }

    private static IScriptedDataConnection UnreachablePostgreSql()
    {
        var created = new PostgreSqlConnectionFactory(NullLogger<PostgreSqlConnectionFactory>.Instance, NullLogger<PostgreSqlConnection>.Instance) { DefaultMaxParametersBeforeTempTable = 50 }
            .Create(
                new PostgreSqlConnectionConfiguration
                {
                    Name = "Unreachable",
                    Host = "127.0.0.1",
                    Database = "TestDb",
                    Port = 1,
                    SslMode = "Disable",
                    CommandTimeout = 5,
                    ConnectionTimeout = 1,
                    MaxSerialInsert = 1000,
                    MinPoolSize = 0,
                    MaxPoolSize = 1,
                    DefaultSchema = "public",
                    AuthenticationType = "None",
                },
                resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        return new PostgreSqlScriptConnection(created.Value.ShouldBeOfType<PostgreSqlConnection>());
    }

    // A Stream and a Read of one script on one unreachable connection: the Stream must fail as the Read does, by the same first
    // code, and carry neither refusal code anywhere.
    private static async Task StreamFailsAsAReadDoes(IScriptedDataConnection connection)
    {
        var streamed = await connection.Execute(new ScriptStreamCommand("SELECT 1 AS one", [], null), TestContext.Current.CancellationToken);
        var read = await connection.Execute(new ScriptReadCommand("SELECT 1 AS one", [], null), TestContext.Current.CancellationToken);

        streamed.IsSuccess.ShouldBeFalse();
        read.IsSuccess.ShouldBeFalse();
        var streamedCodes = streamed.Messages.Select(message => message.Code).ToList();
        streamedCodes.ShouldNotContain(StreamNotRouted);
        streamedCodes.ShouldNotContain(NotRead);
        streamed.FirstFailureMessage().ShouldNotBeNull().Message.Code.ShouldBe(read.FirstFailureMessage().ShouldNotBeNull().Message.Code);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataGateway")]
    public Task SqlServerRoutesAStreamToItsStreamedRead() => StreamFailsAsAReadDoes(UnreachableSqlServer());

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataGateway")]
    public Task PostgreSqlRoutesAStreamToItsStreamedRead() => StreamFailsAsAReadDoes(UnreachablePostgreSql());
}
