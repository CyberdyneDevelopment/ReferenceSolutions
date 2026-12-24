using Fdw.Data.MsSql;
using FdwReferenceConnections.MsSql.Mapping;
using FdwReferenceConnections.MsSql.Tests.Mapping.Fakes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// FDW-9149: the row mapping of <see cref="MsSqlConnection"/> over a real <see cref="SqlDataReader"/>. These are the cases the empty, skipped
/// <c>IntegrationTestDocumentation</c> test listed: the context built once from the reader and the schema (<see cref="RowMappingContext.Create"/>), and a row mapped
/// through it (<see cref="MsSqlConnection.MapReaderRowToDictionary"/>). Each test reads one row of a one-line query from the server the round provides through
/// <c>FDW_TEST_MSSQL_CONNECTION</c> and skips, as the other real-MsSql tests do, when the variable is not set.
/// </summary>
public sealed class RealMsSqlRowMappingTests
{
    // Column order Big, Nothing, Words: a schema that lists its fields in another order tells an ordinal read from the schema from one read from the result set.
    private const string OneRow = "SELECT CAST(7 AS bigint) AS Big, CAST(NULL AS int) AS Nothing, N'text' AS Words";

    private const string TwoNulls = "SELECT CAST(NULL AS int) AS WithConverter, CAST(NULL AS int) AS WithoutConverter";

    private static async Task OnTheRow(string sql, Action<SqlDataReader> check)
    {
        var connection = Environment.GetEnvironmentVariable(RealMsSqlKeysFixture.ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connection))
        {
            Assert.Skip($"Set {RealMsSqlKeysFixture.ConnectionVariable} to a dev SQL Server connection string to run the real-MsSql row mapping tests.");
            return;
        }

        await using var open = new SqlConnection(connection);
        await open.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, open);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        (await reader.ReadAsync(TestContext.Current.CancellationToken)).ShouldBeTrue("the query answers one row");
        check(reader);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public Task TheConverterOfEachFieldIsResolvedWhenTheContextIsCreated() => OnTheRow(OneRow, reader =>
    {
        var context = MsSqlConnection.CreateMappingContext(
            reader, FakeStorageContainer.Create(FakeField.Create("Big", MsSqlConverters.Int32.Id), FakeField.Create("Words")));

        context.Converters[0].ShouldNotBeNull("a field that states a converter has it before any row is mapped").Id.ShouldBe(MsSqlConverters.Int32.Id);
        context.Converters[1].ShouldBeNull("a field that states none has none");
    });

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public Task AFieldTheResultSetLacksGetsOrdinalMinusOneAndMapsToNull() => OnTheRow(OneRow, reader =>
    {
        var context = MsSqlConnection.CreateMappingContext(reader, FakeStorageContainer.Create(FakeField.Create("Words"), FakeField.Create("Absent")));

        context.FieldOrdinals[1].ShouldBe(-1);
        var row = MsSqlConnection.MapReaderRowToDictionary(reader, context);
        try
        {
            row.ShouldContainKey("Absent");
            row["Absent"].ShouldBeNull();
            row["Words"].ShouldBe("text");
        }
        finally
        {
            MsSqlConnection.ReturnDictionary(row);
        }
    });

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public Task OrdinalsFollowTheResultSetAndNotTheOrderOfTheSchema() => OnTheRow(OneRow, reader =>
    {
        var context = MsSqlConnection.CreateMappingContext(reader, FakeStorageContainer.Create(FakeField.Create("Words"), FakeField.Create("Big")));

        context.FieldOrdinals.ShouldBe([reader.GetOrdinal("Words"), reader.GetOrdinal("Big")]);
        context.FieldOrdinals[0].ShouldNotBe(0, "Words is the third column of the query, though the first field of the schema");
        var row = MsSqlConnection.MapReaderRowToDictionary(reader, context);
        try
        {
            row["Words"].ShouldBe("text");
            row["Big"].ShouldBe(7L);
        }
        finally
        {
            MsSqlConnection.ReturnDictionary(row);
        }
    });

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public Task AConverterIsAppliedToTheValueTheReaderGives() => OnTheRow(OneRow, reader =>
    {
        var converted = MsSqlConnection.MapReaderRowToDictionary(
            reader, MsSqlConnection.CreateMappingContext(reader, FakeStorageContainer.Create(FakeField.Create("Big", MsSqlConverters.Int32.Id))));
        var raw = MsSqlConnection.MapReaderRowToDictionary(reader, MsSqlConnection.CreateMappingContext(reader, FakeStorageContainer.Create(FakeField.Create("Big"))));
        try
        {
            converted["Big"].ShouldBeOfType<int>().ShouldBe(7, "the Int32 converter turns the bigint the reader gives into an int");
            raw["Big"].ShouldBeOfType<long>().ShouldBe(7L, "a field with no converter keeps what the reader gives");
        }
        finally
        {
            MsSqlConnection.ReturnDictionary(converted);
            MsSqlConnection.ReturnDictionary(raw);
        }
    });

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public Task ASqlNullMapsToNullWithAndWithoutAConverter() => OnTheRow(TwoNulls, reader =>
    {
        var row = MsSqlConnection.MapReaderRowToDictionary(
            reader,
            MsSqlConnection.CreateMappingContext(
                reader, FakeStorageContainer.Create(FakeField.Create("WithConverter", MsSqlConverters.Int32.Id), FakeField.Create("WithoutConverter"))));
        try
        {
            row.ShouldContainKey("WithConverter");
            row["WithConverter"].ShouldBeNull();
            row.ShouldContainKey("WithoutConverter");
            row["WithoutConverter"].ShouldBeNull();
        }
        finally
        {
            MsSqlConnection.ReturnDictionary(row);
        }
    });
}
