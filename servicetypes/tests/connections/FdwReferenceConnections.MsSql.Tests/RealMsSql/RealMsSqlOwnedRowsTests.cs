using Fdw.Commands.Data;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using FdwReferenceConnections.MsSql.TestDouble;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// A host service reads and writes a declared store for a signed-in person through <see cref="IConfigurationGatewayProvider"/> (FDW-10424): the person's
/// session reaches the database, so the table's security policy shows and takes only that person's rows, in and outside a transaction.
/// </summary>
[Collection(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlOwnedRowsTests(RealMsSqlOwnedRowsFixture database) : IClassFixture<RealMsSqlOwnedRowsFixture>
{
    private readonly Mock<IAuthenticationContextAccessor> _caller = new();

    // One host and one cache: the second person's read of the same query must not be answered with the first person's rows.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachPersonReadsOnlyTheirOwnRowsOutsideATransaction()
    {
        var gateway = Gateway();

        ActAs(database.Ann);
        (await Owners(gateway)).ShouldBe([database.Ann]);
        ActAs(database.Bo);
        (await Owners(gateway)).ShouldBe([database.Bo]);
        ActAs(database.Ann);
        (await Owners(gateway)).ShouldBe([database.Ann]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachPersonReadsAndWritesOnlyTheirOwnRowsInATransaction()
    {
        var gateway = Gateway();

        foreach (var (person, other) in new[] { (database.Ann, database.Bo), (database.Bo, database.Ann) })
        {
            ActAs(person);
            await using (var unit = await Begin(gateway))
            {
                (await Owners(unit)).ShouldBe([person]);
                var own = await unit.Execute<int>(MessageOf(person), database.Messages, TestContext.Current.CancellationToken);
                own.IsSuccess.ShouldBeTrue(own.CurrentMessage);
                (await Owners(unit)).ShouldBe([person, person]);
                (await unit.Rollback(TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
            }

            await using var refused = await Begin(gateway);
            (await refused.Execute<int>(MessageOf(other), database.Messages, TestContext.Current.CancellationToken)).IsFailure.ShouldBeTrue();
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ATransactionKeepsTheSessionOfThePersonWhoBeganIt()
    {
        ActAs(database.Ann);
        await using var unit = await Begin(Gateway());

        ActAs(database.Bo);

        (await Owners(unit)).ShouldBe([database.Ann]);
    }

    private IConfigurationGateway Gateway()
    {
        database.RequireDatabase();
        var gateway = database.Gateways(_caller.Object).Get(RealMsSqlOwnedRowsFixture.Store);
        gateway.IsSuccess.ShouldBeTrue(gateway.CurrentMessage);
        return gateway.Value!;
    }

    private void ActAs(Guid person)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        context.SetupGet(c => c.UserId).Returns(person.ToString());
        _caller.SetupGet(a => a.Current).Returns(context.Object);
    }

    private static async Task<IDataGatewayTransaction> Begin(IConfigurationGateway gateway)
    {
        var begun = await gateway.BeginTransaction(RealMsSqlOwnedRowsFixture.Store, TestContext.Current.CancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        return begun.Value!;
    }

    private static InsertCommand<OwnedMessage> MessageOf(Guid owner) => new(new OwnedMessage { Id = Guid.NewGuid(), OwnerId = owner, Body = "written" });

    private async Task<List<Guid>> Owners(IConfigurationGateway gateway)
        => Owners(await gateway.Execute<IEnumerable<OwnedMessage>>(new QueryCommand<OwnedMessage>(), database.Messages, TestContext.Current.CancellationToken));

    private async Task<List<Guid>> Owners(IDataGatewayTransaction unit)
        => Owners(await unit.Execute<IEnumerable<OwnedMessage>>(new QueryCommand<OwnedMessage>(), database.Messages, TestContext.Current.CancellationToken));

    private static List<Guid> Owners(IGenericResult<IEnumerable<OwnedMessage>> read)
    {
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return [.. read.Value!.Select(message => message.OwnerId)];
    }
}
