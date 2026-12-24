namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// The SQL Server connection type states its DDL dialect: it hands the endpoint a generator that writes SQL Server text, so the generate-DDL
/// endpoint answers a SQL Server connection with that text and not the refusal a type with no dialect gets (FDW-5959).
/// </summary>
[Collection(nameof(MsSqlTestCollection))]
public sealed class MsSqlConnectionTypeDdlDialectTests
{
    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void TheTypeOffersADdlGenerator()
    {
        var generator = new MsSqlConnectionType().DdlGenerator(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        generator.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void TheGeneratorTheTypeOffersWritesSqlServerText()
    {
        var generator = new MsSqlConnectionType().DdlGenerator(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        generator.Value!.TargetDatabase.ShouldBe("MsSql");
    }
}
