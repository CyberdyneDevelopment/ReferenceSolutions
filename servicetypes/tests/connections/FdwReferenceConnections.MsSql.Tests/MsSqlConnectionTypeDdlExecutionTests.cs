using System.Collections.Generic;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Schema.Ddl.Commands;
using Fdw.Schema.Ddl.Definitions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.MsSql.ColumnTypes;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// The SQL Server connection type offers DDL execution (FDW-3617), and refuses before anything runs: a column whose type is none of
/// <see cref="SqlColumnTypes"/>, naming the column and the type, and a connection that is not a SQL Server connection. What it writes and runs on a
/// real server is proven in the real-MsSql tests.
/// </summary>
[Collection(nameof(MsSqlTestCollection))]
public sealed class MsSqlConnectionTypeDdlExecutionTests
{
    private static CreateTableCommand Table(string sqlType) => new()
    {
        TableName = "Teams",
        Columns = [new DdlColumnDefinition { Name = "Id", SqlType = sqlType }],
    };

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void TheTypeOffersDdlExecution()
    {
        new MsSqlConnectionType().ShouldBeAssignableTo<IDdlExecution>();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task AColumnWhoseTypeIsNoSqlServerColumnTypeIsRefusedNamingTheColumnAndTheTypeAndNothingRuns()
    {
        var connection = new MsSqlConnection(
            NullLogger<MsSqlConnection>.Instance,
            new MsSqlConnectionConfiguration(),
            connectionString: "Server=unused;",
            commandTimeoutSeconds: 30,
            authenticationContextAccessor: null)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
        };

        // The type is refused before the connection is asked to do anything, so a connection that reaches no server is enough.
        var result = await new MsSqlConnectionType().ExecuteDdl(connection, [Table("sparkles")], TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.FailureReason().Code.ShouldBe("MSSQLDDL-21001");
        result.FailureReason().Message.ShouldContain("Id");
        result.FailureReason().Message.ShouldContain("sparkles");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task AConnectionThatIsNotASqlServerConnectionIsRefused()
    {
        IReadOnlyList<IDdlCommand> commands = [Table("int")];

        var result = await new MsSqlConnectionType().ExecuteDdl(Mock.Of<IGenericConnection>(), commands, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.FailureReason().Code.ShouldBe("MSSQLDDL-91001");
    }
}
