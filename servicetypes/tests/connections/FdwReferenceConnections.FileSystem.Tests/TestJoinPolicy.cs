using Fdw.Data.Abstractions;
using Fdw.Results;
using Moq;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>The join policy a server's settings answer, for a connection built in a test (FDW-8053).</summary>
internal static class TestJoinPolicy
{
    /// <summary>Gets a policy of a server whose joins in memory ignore case.</summary>
    public static IInMemoryJoinPolicy IgnoringCase => Answering(true);

    /// <summary>Gets a policy of a server that states whether its joins in memory ignore case.</summary>
    public static IInMemoryJoinPolicy Answering(bool ignoresCase) =>
        Mock.Of<IInMemoryJoinPolicy>(policy =>
            policy.IgnoresCase(It.IsAny<CancellationToken>()) == Task.FromResult<IGenericResult<bool>>(GenericResult<bool>.Success(ignoresCase)));
}
