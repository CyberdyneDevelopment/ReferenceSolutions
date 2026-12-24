using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FdwReferenceConnections.MsSql.Discovery;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.Discovery;

/// <summary>
/// A table that has a key the login cannot see is said by name (FDW-6309). The catalog answers a login without the permission with no
/// row and no error, so a discovery that read no key could mean a table with none or a key it could not see.
/// </summary>
public sealed class MsSqlKeyVisibilityTests
{
    private static IReadOnlyList<string> Check(
        IReadOnlyList<TableKeyProperties> properties,
        bool primaryKeyRead = false,
        bool foreignKeysRead = false,
        bool foreignKeysAsked = true)
        => MsSqlKeyVisibility
            .Check(properties, (_, _) => primaryKeyRead, (_, _) => foreignKeysRead, foreignKeysAsked, NullLogger.Instance)
            .Select(message => message.Message)
            .ToList();

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableWhoseKeyMetadataTheLoginCannotSeeIsSaidOnceByName()
    {
        var warnings = Check([new TableKeyProperties("prc", "Price", HasPrimaryKey: null, HasForeignKey: null)]);

        warnings.Count.ShouldBe(1);
        warnings.Single().ShouldContain("prc.Price");
        warnings.Single().ShouldContain("cannot see");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableReportedToHaveAPrimaryKeyThatWasNotReadIsSaid()
    {
        var warnings = Check([new TableKeyProperties("prc", "Price", HasPrimaryKey: 1, HasForeignKey: 0)], primaryKeyRead: false);

        warnings.Single().ShouldContain("prc.Price");
        warnings.Single().ShouldContain("primary key");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableReportedToHaveForeignKeysThatWereNotReadIsSaid()
    {
        var warnings = Check([new TableKeyProperties("prc", "Price", HasPrimaryKey: 1, HasForeignKey: 1)], primaryKeyRead: true, foreignKeysRead: false);

        warnings.Single().ShouldContain("foreign keys");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ForeignKeysThatWereNotAskedForAreNotMissedWhenTheyAreAbsent()
    {
        var warnings = Check(
            [new TableKeyProperties("prc", "Price", HasPrimaryKey: 1, HasForeignKey: 1)],
            primaryKeyRead: true,
            foreignKeysRead: false,
            foreignKeysAsked: false);

        warnings.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableWithNoKeyAndNoneReadIsNotAWarning()
    {
        Check([new TableKeyProperties("dbo", "Log", HasPrimaryKey: 0, HasForeignKey: 0)]).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void EveryKeyReportedAndReadIsNotAWarning()
    {
        Check(
            [new TableKeyProperties("prc", "Price", HasPrimaryKey: 1, HasForeignKey: 1)],
            primaryKeyRead: true,
            foreignKeysRead: true).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ReadingThePropertiesWithACancelledTokenIsCancelledBeforeItReachesTheServer()
    {
        using var closed = new SqlConnection("Server=127.0.0.1,1;Database=none;Connect Timeout=1");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<System.OperationCanceledException>(
            () => MsSqlKeyVisibility.ReadProperties(closed, cancelled.Token));
    }
}
