using Fdw.Data.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// A host resolves the file connection factory while it starts, before the Settings service type registers the join policy (FDW-8053): the
/// factory must be made then, and again once the policy is registered.
/// </summary>
public sealed class FileSystemConnectionFactoryResolutionTests
{
    [Theory]
    [Trait("Category", "DataSets.FDW8053")]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFactoryIsMadeWithAndWithoutARegisteredJoinPolicy(bool policyRegistered)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFileSystemConnectionFactory, FileSystemConnectionFactory>();
        if (policyRegistered)
        {
            services.AddSingleton<IInMemoryJoinPolicy>(TestJoinPolicy.IgnoringCase);
        }

        using var provider = services.BuildServiceProvider();

        provider.GetService<IFileSystemConnectionFactory>().ShouldNotBeNull();
    }
}
