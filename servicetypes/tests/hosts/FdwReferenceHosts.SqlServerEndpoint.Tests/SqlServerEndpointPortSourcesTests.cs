using System.Net;
using Fdw.Results;
using FdwReferenceHosts.SqlServerEndpoint.PortSources;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceHosts.SqlServerEndpoint.Tests;

/// <summary>
/// Covers where the SQL Server endpoint's port comes from (FDW-5848): the row states a source, the source gives the
/// port, and every way the row or the slot file falls short is refused with its own message and never defaulted.
/// </summary>
public sealed class SqlServerEndpointPortSourcesTests : IDisposable
{
    private const string Row = "ReferenceSqlEndpoint";

    private static readonly IPAddress Any = IPAddress.Any;

    private readonly string _folder = Directory.CreateTempSubdirectory("slot-files-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string SlotFile(string name, string json)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, json);
        return path;
    }

    private static IGenericResult<IPEndPoint> Read(string? source, int port, string? slotFilePath)
        => SqlServerEndpointPortSources.Read(Row, source, port, Any, slotFilePath, NullLogger.Instance);

    private static void ShouldBeRefusedWith(IGenericResult<IPEndPoint> result, int messageNumber)
    {
        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldEndWith("-" + messageNumber);
    }

    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ARowThatStatesNoPortSourceIsRefusedRatherThanGivenOne(string? source)
        => ShouldBeRefusedWith(Read(source, 1433, null), 62406);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void ARowThatNamesAnUnknownPortSourceIsRefused()
        => ShouldBeRefusedWith(Read("Registry", 1433, null), 62407);

    [Fact]
    [Trait("Priority", "P2")]
    [Trait("Category", "SqlServerEndpoint")]
    public void TheKnownNamesAreTheTwoSourcesATypeCollectionOffers()
    {
        SqlServerEndpointPortSources.KnownNames().ShouldContain("OwnPort");
        SqlServerEndpointPortSources.KnownNames().ShouldContain("SlotFile");
        SqlServerEndpointPortSources.All().Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void OwnPortListensOnTheRowsPort()
    {
        var result = Read("OwnPort", 1433, null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(new IPEndPoint(Any, 1433));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void OwnPortIgnoresASlotFileTheHostAlsoDeclares()
    {
        var file = SlotFile("slot-b.json", """{ "ports": { "tds": 1434 } }""");

        Read("OwnPort", 1433, file).Value.ShouldBe(new IPEndPoint(Any, 1433));
    }

    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void OwnPortRefusesAPortThatIsNotATcpPortRatherThanPickingOne(int port)
        => ShouldBeRefusedWith(Read("OwnPort", port, null), 62412);

    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    [InlineData("slot-a.json", 1433)]
    [InlineData("slot-b.json", 1434)]
    public void SlotFileListensOnThePortEachSlotsFileStates(string name, int expected)
    {
        var file = SlotFile(name, $$"""{ "app": "reference-api", "ports": { "web": 5060, "tds": {{expected}} } }""");

        var result = Read("SlotFile", 0, file);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(new IPEndPoint(Any, expected));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void SlotFileTakesAPortWrittenAsText()
    {
        var file = SlotFile("slot-a.json", """{ "ports": { "tds": "1433" } }""");

        Read("SlotFile", 0, file).Value.ShouldBe(new IPEndPoint(Any, 1433));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void SlotFileRefusesARowThatAlsoStatesAPort()
    {
        var file = SlotFile("slot-a.json", """{ "ports": { "tds": 1433 } }""");

        ShouldBeRefusedWith(Read("SlotFile", 1433, file), 62411);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void SlotFileRefusesAHostThatDeclaresNoSlotFile()
        => ShouldBeRefusedWith(Read("SlotFile", 0, null), 62408);

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void SlotFileRefusesAFileThatCannotBeRead()
    {
        var result = Read("SlotFile", 0, Path.Combine(_folder, "missing.json"));

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldNotEndWith("-62408");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    public void SlotFileRefusesAFileThatStatesNoTdsPort()
    {
        var file = SlotFile("slot-a.json", """{ "ports": { "web": 5060 } }""");

        ShouldBeRefusedWith(Read("SlotFile", 0, file), 62409);
    }

    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "SqlServerEndpoint")]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-5")]
    [InlineData("\"sql\"")]
    [InlineData("1433.5")]
    public void SlotFileRefusesAPortThatIsNotATcpPort(string stated)
    {
        var file = SlotFile("slot-a.json", $$"""{ "ports": { "tds": {{stated}} } }""");

        ShouldBeRefusedWith(Read("SlotFile", 0, file), 62410);
    }
}
