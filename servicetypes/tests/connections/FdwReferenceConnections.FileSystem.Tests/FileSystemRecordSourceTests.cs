using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// Tests for the file connection's record source (FDW-4911, FDW-4967): a file whose format parses incrementally is streamed from disk as it
/// is parsed, in its row order, over the fields the file itself carries (JSON and JSON Lines included, FDW-4971); a read that states an
/// ordering is read whole, explicitly.
/// </summary>
[Collection("FileSystemRecordFormats")]
public sealed class FileSystemRecordSourceTests
{
    private static readonly List<Dictionary<string, object?>> Teams =
    [
        new() { ["Team"] = "Bears", ["Wins"] = "3" },
        new() { ["Team"] = "Lions", ["Wins"] = "5" },
        new() { ["Team"] = "Colts", ["Wins"] = "1" },
    ];

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACsvFileStreamsInItsRowOrderOverItsOwnFields()
    {
        await InRoot(async (connection, root) =>
        {
            var container = Csv("teams.csv");
            var write = await connection.Execute<int>(
                CommandStub.Insert(Teams.Cast<IReadOnlyDictionary<string, object?>>().ToList()), container, TestContext.Current.CancellationToken);
            write.IsSuccess.ShouldBeTrue(write.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "write failed");

            var opened = await connection.OpenRecordSource(CommandStub.Query(ordering: null, paging: null), container, TestContext.Current.CancellationToken);

            opened.IsSuccess.ShouldBeTrue(opened.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "open failed");
            await using var source = opened.Value.ShouldNotBeNull();
            source.ShouldBeOfType<StreamedFileRecordSource>();
            source.Schema.Fields.Select(f => f.Name).ShouldBe(["Team", "Wins"]);
            (await Column(source, "Team")).ShouldBe(["Bears", "Lions", "Colts"]);
        });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AFileFarLargerThanABatchStreamsEveryRowExactlyOnce()
    {
        await InRoot(async (connection, root) =>
        {
            const int rows = 120_000;
            await File.WriteAllLinesAsync(
                Path.Combine(root, "big.csv"),
                ["Id,Name", .. Enumerable.Range(0, rows).Select(i => $"{i},name-{i}")],
                TestContext.Current.CancellationToken);

            var opened = await connection.OpenRecordSource(CommandStub.Query(ordering: null, paging: null), Csv("big.csv"), TestContext.Current.CancellationToken);

            opened.IsSuccess.ShouldBeTrue(opened.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "open failed");
            await using var source = opened.Value.ShouldNotBeNull();
            source.ShouldBeOfType<StreamedFileRecordSource>();
            var ids = await Column(source, "Id");
            ids.Count.ShouldBe(rows);
            ids.Distinct().Count().ShouldBe(rows);
            ids[^1].ShouldBe((rows - 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        });
    }

    // FDW-10437: a Json or JsonLines record holds its field names, so the container may declare none.
    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("teams.json", "Json", "[{\"Team\":\"Bears\",\"Wins\":3},{\"Team\":\"Lions\",\"Wins\":5}]")]
    [InlineData("teams.jsonl", "JsonLines", "{\"Team\":\"Bears\",\"Wins\":3}\n{\"Team\":\"Lions\",\"Wins\":5}\n")]
    public async Task AJsonFileWhoseContainerDeclaresNoFieldsStreamsOverItsOwnFields(string file, string format, string content)
    {
        await InRoot(async (connection, root) =>
        {
            await File.WriteAllTextAsync(Path.Combine(root, file), content, TestContext.Current.CancellationToken);

            var opened = await connection.OpenRecordSource(
                CommandStub.Query(ordering: null, paging: null), WithoutFields(file, format), TestContext.Current.CancellationToken);

            opened.IsSuccess.ShouldBeTrue(opened.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "open failed");
            await using var source = opened.Value.ShouldNotBeNull();
            source.Schema.Fields.Select(f => f.Name).ShouldBe(["Team", "Wins"]);
            (await Column(source, "Team")).ShouldBe(["Bears", "Lions"]);
        });
    }

    // FDW-10451: these formats give a record the declared fields only.
    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("teams.csv", "Delimited", "Team,Wins\nBears,3\n", false)]
    [InlineData("teams.csv", "Delimited", "Team,Wins\nBears,3\n", true)]
    [InlineData("teams.txt", "FixedWidth", "Bears3\n", false)]
    [InlineData("teams.txt", "FixedWidth", "Bears3\n", true)]
    [InlineData("teams.xml", "Xml", "<Rows><Row><Team>Bears</Team></Row></Rows>", false)]
    [InlineData("teams.xml", "Xml", "<Rows><Row><Team>Bears</Team></Row></Rows>", true)]
    public async Task AFileWhoseFormatTakesTheDeclaredFieldsIsRefusedWithoutThem(string file, string format, string content, bool whole)
    {
        await InRoot(async (connection, root) =>
        {
            await File.WriteAllTextAsync(Path.Combine(root, file), content, TestContext.Current.CancellationToken);
            var ordering = whole
                ? new OrderingExpression { OrderedFields = [new OrderedField { PropertyName = "Team", Direction = SortDirections.ByName("Ascending") }] }
                : null;

            var opened = await connection.OpenRecordSource(
                CommandStub.Query(ordering, paging: null), WithoutFields(file, format), TestContext.Current.CancellationToken);

            Refused(opened);

            // The file is released: it opens without sharing.
            await using var alone = new FileStream(Path.Combine(root, file), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        });
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("teams.csv", "Delimited")]
    [InlineData("teams.txt", "FixedWidth")]
    [InlineData("teams.xlsx", "Xlsx")]
    [InlineData("teams.xml", "Xml")]
    public async Task AWriteToAFormatThatTakesTheDeclaredFieldsIsRefusedWithoutThem(string file, string format)
    {
        await InRoot(async (connection, root) =>
        {
            var write = await connection.Execute<int>(
                CommandStub.Insert(Teams.Cast<IReadOnlyDictionary<string, object?>>().ToList()), WithoutFields(file, format), TestContext.Current.CancellationToken);

            Refused(write);
            File.Exists(Path.Combine(root, file)).ShouldBeFalse();
        });
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStreamedFileCanBeLeftPartWayAndIsReleased()
    {
        await InRoot(async (connection, root) =>
        {
            await File.WriteAllLinesAsync(
                Path.Combine(root, "big.csv"), ["Id,Name", .. Enumerable.Range(0, 10_000).Select(i => $"{i},n{i}")], TestContext.Current.CancellationToken);

            var opened = await connection.OpenRecordSource(CommandStub.Query(ordering: null, paging: null), Csv("big.csv"), TestContext.Current.CancellationToken);
            var source = opened.Value.ShouldNotBeNull();
            var taken = 0;
            await foreach (var record in source.Read(TestContext.Current.CancellationToken))
            {
                record.IsSuccess.ShouldBeTrue();
                if (++taken == 5)
                    break;
            }

            await source.DisposeAsync();

            // Released: the file can be replaced at once.
            File.Delete(Path.Combine(root, "big.csv"));
            taken.ShouldBe(5);
        });
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("teams.json", "Json")]
    [InlineData("teams.jsonl", "JsonLines")]
    public async Task AJsonOrJsonLinesFileStreamsRecordByRecord(string file, string format)
    {
        await InRoot(async (connection, root) =>
        {
            var container = ContainerStub.Build(file, format, ["Team", "Wins"], new Dictionary<string, object>(), fieldMetadata: null);
            var write = await connection.Execute<int>(
                CommandStub.Insert(Teams.Cast<IReadOnlyDictionary<string, object?>>().ToList()), container, TestContext.Current.CancellationToken);
            write.IsSuccess.ShouldBeTrue(write.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "write failed");

            var opened = await connection.OpenRecordSource(CommandStub.Query(ordering: null, paging: null), container, TestContext.Current.CancellationToken);

            opened.IsSuccess.ShouldBeTrue(opened.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "open failed");
            await using var source = opened.Value.ShouldNotBeNull();
            source.ShouldBeOfType<StreamedFileRecordSource>();
            (await Column(source, "Team")).ShouldBe(["Bears", "Lions", "Colts"]);
        });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AReadThatStatesAnOrderingIsReadWholeExplicitlyAndComesBackInThatOrder()
    {
        await InRoot(async (connection, root) =>
        {
            var container = Csv("teams.csv");
            var write = await connection.Execute<int>(
                CommandStub.Insert(Teams.Cast<IReadOnlyDictionary<string, object?>>().ToList()), container, TestContext.Current.CancellationToken);
            write.IsSuccess.ShouldBeTrue(write.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "write failed");
            var byWins = new OrderingExpression
            {
                OrderedFields = [new OrderedField { PropertyName = "Wins", Direction = SortDirections.ByName("Descending") }],
            };

            var opened = await connection.OpenRecordSource(CommandStub.Query(byWins, paging: null), container, TestContext.Current.CancellationToken);

            opened.IsSuccess.ShouldBeTrue(opened.Messages.Select(m => m.ToString()).FirstOrDefault() ?? "open failed");
            await using var source = opened.Value.ShouldNotBeNull();
            source.ShouldNotBeOfType<StreamedFileRecordSource>();
            (await Column(source, "Team")).ShouldBe(["Lions", "Bears", "Colts"]);
        });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheFileConnectionOpensARecordSourceSoAStableReadNeverPagesAFile()
    {
        var connection = new FileSystemConnection(new FileSystemConnectionConfiguration { Root = Path.GetTempPath() }, logger: null, joinPolicy: TestJoinPolicy.IgnoringCase);

        connection.ShouldBeAssignableTo<IRecordSourceConnection>();
    }

    private static IDataContainer WithoutFields(string file, string format) =>
        ContainerStub.Build(file, format, [], new Dictionary<string, object>(), fieldMetadata: null);

    private static void Refused(IGenericResult result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Messages.Select(m => m.ToString()).ShouldContain(m => m != null && m.Contains("declare its fields", StringComparison.Ordinal));
    }

    private static async Task InRoot(Func<FileSystemConnection, string, Task> test)
    {
        var root = Directory.CreateTempSubdirectory("fdw-fs-recordsource-").FullName;
        try
        {
            await test(new FileSystemConnection(new FileSystemConnectionConfiguration { Root = root }, logger: null, joinPolicy: TestJoinPolicy.IgnoringCase), root);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task<List<string>> Column(Fdw.Data.RowSources.Abstractions.IRecordSource<Fdw.Data.RowSources.Abstractions.DataRecord> source, string field)
    {
        var values = new List<string>();
        await foreach (var record in source.Read(TestContext.Current.CancellationToken))
        {
            record.IsSuccess.ShouldBeTrue(record.CurrentMessage);
            values.Add(record.Value[field]!.ToString()!);
        }

        return values;
    }

    private static IDataContainer Csv(string file) =>
        Csv(file, file == "teams.csv" ? ["Team", "Wins"] : ["Id", "Name"]);

    private static IDataContainer Csv(string file, IReadOnlyList<string> fields) =>
        ContainerStub.Build(
            file,
            "Delimited",
            fields,
            new Dictionary<string, object> { ["HasHeader"] = true, ["Separator"] = "," },
            fieldMetadata: null);
}
