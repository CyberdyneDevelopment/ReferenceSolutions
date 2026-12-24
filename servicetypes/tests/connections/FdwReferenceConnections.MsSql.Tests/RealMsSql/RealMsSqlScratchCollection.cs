namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// Serializes the test classes that use the one scratch SQL Server database named by <c>FDW_TEST_MSSQL_CONNECTION</c> (FDW-7397). The key discovery reads the whole catalog of that
/// database while the DDL tests create and drop tables in it; xUnit runs classes with no collection in parallel, and a catalog read and a DDL statement can deadlock. A collection
/// serializes only inside one test process.
/// </summary>
[CollectionDefinition(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlScratchCollection
{
}
