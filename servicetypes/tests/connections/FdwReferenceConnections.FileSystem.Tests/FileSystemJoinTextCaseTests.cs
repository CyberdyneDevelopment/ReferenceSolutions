using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// A join between two files matches text as the server configures (FDW-8053): the connection hands the server's choice to the evaluator that
/// runs the join, a connection the host's factory makes once the policy is registered carries it, and one made without it refuses a join whose
/// key texts differ only in case.
/// </summary>
[Collection("FileSystemRecordFormats")]
public sealed class FileSystemJoinTextCaseTests
{
    private static readonly Dictionary<string, object> Delimited = new() { ["HasHeader"] = true, ["Separator"] = "," };

    [Theory]
    [Trait("Category", "DataSets.FDW8053")]
    [InlineData(true, new[] { "1", "2" })]
    [InlineData(false, new[] { "2" })]
    public async Task AConnectionTheHostsFactoryMakesOnceThePolicyIsRegisteredJoinsAsTheServerChooses(bool ignoresCase, string[] kept)
    {
        var read = await JoinThroughTheFactory(TestJoinPolicy.Answering(ignoresCase));

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value!.Select(row => row["Id"]!.ToString()).ShouldBe(kept);
    }

    // The connection a host reads its server configuration through is made before any policy is registered.
    [Fact]
    [Trait("Category", "DataSets.FDW8053")]
    public async Task AConnectionMadeWithoutAPolicyRefusesAJoinWhoseKeysDifferOnlyInCase()
    {
        var read = await JoinThroughTheFactory(policy: null);

        read.IsFailure.ShouldBeTrue();
        read.CurrentMessage.ShouldNotBeNull().ShouldContain("IInMemoryJoinPolicy");
    }

    // Two orders, "ABC" and "abc", joined to the one customer "abc" through a connection the registered factory makes.
    private static async Task<IGenericResult<IEnumerable<IReadOnlyDictionary<string, object?>>>> JoinThroughTheFactory(IInMemoryJoinPolicy? policy)
    {
        var root = Directory.CreateTempSubdirectory("fdw-fs-joincase-").FullName;
        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IFileSystemConnectionFactory, FileSystemConnectionFactory>();
            if (policy is not null)
            {
                services.AddSingleton(policy);
            }

            using var provider = services.BuildServiceProvider();
            var made = provider.GetRequiredService<IFileSystemConnectionFactory>()
                .Create(new FileSystemConnectionConfiguration { Name = "Store", Root = root });
            made.IsSuccess.ShouldBeTrue(made.CurrentMessage);
            var connection = made.Value.ShouldBeOfType<FileSystemConnection>();

            var orders = ContainerStub.Build("orders.csv", "Delimited", ["Id", "Customer"], Delimited, fieldMetadata: null);
            var customers = ContainerStub.Build("customers.csv", "Delimited", ["Code"], Delimited, fieldMetadata: null);
            var folder = new Mock<IDataNodePath>();
            folder.Setup(f => f.Name).Returns("root");
            folder.Setup(f => f.Container("customers")).Returns(GenericResult<IDataContainer>.Success(customers));
            Mock.Get(orders).Setup(c => c.Parent).Returns(folder.Object);

            await Write(connection, orders, [Row(("Id", "1"), ("Customer", "ABC")), Row(("Id", "2"), ("Customer", "abc"))]);
            await Write(connection, customers, [Row(("Code", "abc"))]);

            return await connection.Execute<IEnumerable<IReadOnlyDictionary<string, object?>>>(
                CommandStub.QueryJoining(new JoinExpression
                {
                    TargetContainerName = "customers", JoinType = "INNER", JoinConditions = [("Customer", "Code")],
                }),
                orders,
                TestContext.Current.CancellationToken);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static Dictionary<string, object?> Row(params (string Field, object? Value)[] values) =>
        values.ToDictionary(v => v.Field, v => v.Value);

    private static async Task Write(
        FileSystemConnection connection, IDataContainer container, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows)
    {
        var write = await connection.Execute<int>(CommandStub.Insert(rows), container, TestContext.Current.CancellationToken);
        write.IsSuccess.ShouldBeTrue(write.CurrentMessage);
    }
}
