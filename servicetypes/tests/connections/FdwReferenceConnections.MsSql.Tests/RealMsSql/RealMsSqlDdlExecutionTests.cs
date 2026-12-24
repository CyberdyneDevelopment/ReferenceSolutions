using System.Threading.Tasks;
using Fdw.Schema.Ddl.Commands;
using Fdw.Schema.Ddl.Definitions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// The SQL Server connection type runs DDL on a real database (FDW-3617): the table is made with the columns, nullability, identity and key
/// the commands state, a column type spelled the way a request spells it is the SQL Server type, a name that is an attack is that literal
/// name and runs nothing else, and a script that fails part way leaves nothing behind. They skip, visibly, unless
/// <c>FDW_TEST_MSSQL_CONNECTION</c> names a server.
/// </summary>
[Collection(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlDdlExecutionTests(RealMsSqlDdlFixture fixture) : IClassFixture<RealMsSqlDdlFixture>
{
    private static CreateTableCommand Table(string schema, string name, params DdlColumnDefinition[] columns) => new()
    {
        SchemaName = schema,
        TableName = name,
        Columns = columns,
    };

    private Task<Fdw.Results.IGenericResult> Run(params IDdlCommand[] commands)
        => new MsSqlConnectionType().ExecuteDdl(fixture.Connect(), commands, TestContext.Current.CancellationToken);

    private async Task<long> Count(string sql) => System.Convert.ToInt64(await fixture.Scalar(sql), System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATableIsMadeWithTheColumnsTypesNullabilityIdentityAndKeyTheCommandStates()
    {
        fixture.RequireDatabase();
        var create = new CreateTableCommand
        {
            SchemaName = fixture.Schema,
            TableName = "Teams",
            Columns =
            [
                new DdlColumnDefinition { Name = "Id", SqlType = "integer", IsNullable = false, IsIdentity = true },
                new DdlColumnDefinition { Name = "Name", SqlType = "string", MaxLength = 50, IsNullable = false },
                new DdlColumnDefinition { Name = "Note", SqlType = "nvarchar", MaxLength = -1 },
            ],
            PrimaryKeyName = "PK_Teams",
            PrimaryKeyColumns = ["Id"],
        };

        var result = await Run(create);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        var columns = $"sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id WHERE c.object_id = OBJECT_ID(N'[{fixture.Schema}].[Teams]')";
        (await Count($"SELECT COUNT(*) FROM {columns} AND c.name = N'Id' AND t.name = N'int' AND c.is_identity = 1 AND c.is_nullable = 0")).ShouldBe(1);
        (await Count($"SELECT COUNT(*) FROM {columns} AND c.name = N'Name' AND t.name = N'nvarchar' AND c.max_length = 100 AND c.is_nullable = 0")).ShouldBe(1);
        (await Count($"SELECT COUNT(*) FROM {columns} AND c.name = N'Note' AND t.name = N'nvarchar' AND c.max_length = -1 AND c.is_nullable = 1")).ShouldBe(1);
        (await Count($"SELECT COUNT(*) FROM sys.key_constraints WHERE type = N'PK' AND name = N'PK_Teams' AND parent_object_id = OBJECT_ID(N'[{fixture.Schema}].[Teams]')")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task RunningTheSameTableAgainSucceedsAndChangesNothing()
    {
        fixture.RequireDatabase();
        var create = Table(fixture.Schema, "Twice", new DdlColumnDefinition { Name = "Id", SqlType = "int" });

        var first = await Run(create);
        var second = await Run(create);

        first.IsSuccess.ShouldBeTrue(first.CurrentMessage);
        second.IsSuccess.ShouldBeTrue(second.CurrentMessage);
        (await Count($"SELECT COUNT(*) FROM sys.tables WHERE name = N'Twice' AND schema_id = SCHEMA_ID(N'{fixture.Schema}')")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANameThatIsAnAttackIsThatLiteralNameAndRunsNothingElse()
    {
        fixture.RequireDatabase();
        await fixture.Exec($"CREATE TABLE [{fixture.Schema}].[Victim] (Id INT NULL)");
        const string attack = "x]; DROP TABLE [Victim];--";

        var result = await Run(Table(fixture.Schema, attack, new DdlColumnDefinition { Name = "Id", SqlType = "int" }));

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        (await Count($"SELECT COUNT(*) FROM sys.tables WHERE name = N'Victim' AND schema_id = SCHEMA_ID(N'{fixture.Schema}')")).ShouldBe(1);
        (await Count($"SELECT COUNT(*) FROM sys.tables WHERE name = N'x]; DROP TABLE [Victim];--' AND schema_id = SCHEMA_ID(N'{fixture.Schema}')")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AScriptThatFailsPartWayLeavesNoTableBehind()
    {
        fixture.RequireDatabase();
        var good = Table(fixture.Schema, "RolledBack", new DdlColumnDefinition { Name = "Id", SqlType = "int" });
        var bad = Table(
            fixture.Schema,
            "Broken",
            new DdlColumnDefinition { Name = "Dup", SqlType = "int" },
            new DdlColumnDefinition { Name = "Dup", SqlType = "int" });

        var result = await Run(good, bad);

        result.IsSuccess.ShouldBeFalse();
        (await Count($"SELECT COUNT(*) FROM sys.tables WHERE name IN (N'RolledBack', N'Broken') AND schema_id = SCHEMA_ID(N'{fixture.Schema}')")).ShouldBe(0);
    }
}
