using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Web.Http.Abstractions.Security;
using FdwReferenceConnections.FileSystem.Registration;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// Asserts that a connection kind with no session-context concept reports one cache partition for every
/// caller acting in one tenant, and a different one for each tenant.
/// </summary>
/// <remarks>
/// <para>
/// The kind never describes the calling principal to the store it opens, so two users of one tenant cannot
/// be told apart by the store and share a partition: partitioning them would fragment identical data per
/// user and strip the cache of nearly every hit while protecting nothing. A cached read is keyed by the data
/// store's name, and a name is unique only within a tenant, so two tenants may each hold a store of one name
/// on different connections: the partition carries the tenant, or the second tenant is given the first
/// tenant's cached rows (FDW-9319; <c>NoSessionContextBase.CachePartition</c>).
/// </para>
/// <para>
/// This is the counterpart to <see cref="FileSystemSessionContextDeclarationTests"/>: that one holds
/// "declares nothing, needs nothing"; this one holds "declares nothing, costs nothing".
/// </para>
/// </remarks>
public sealed class FileSystemCachePartitionTests
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ReportsOnePartitionForEveryCallerOfOneTenant()
    {
        // Arrange: two different users acting in the same tenant, and a system context working for it.
        var connectionType = new FileSystemConnectionType();
        var tenant = Guid.NewGuid();

        // Act
        var partitions = new HashSet<string>(StringComparer.Ordinal)
        {
            connectionType.CachePartition(new StubAuthenticationContext(Guid.NewGuid(), tenant)),
            connectionType.CachePartition(new StubAuthenticationContext(Guid.NewGuid(), tenant)),
            connectionType.CachePartition(new SystemAuthenticationContext(tenant)),
        };

        // Assert: one partition. The store cannot tell these callers apart, so neither should the key.
        partitions.Count.ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ReportsADifferentPartitionForEachTenant()
    {
        // Why: two tenants may each hold a data store of one name; the key's other parts are the same for both, so the
        // partition is what keeps the second tenant from being given the first tenant's cached rows (FDW-9319).
        var connectionType = new FileSystemConnectionType();

        var first = connectionType.CachePartition(new StubAuthenticationContext(Guid.NewGuid(), Guid.NewGuid()));
        var second = connectionType.CachePartition(new StubAuthenticationContext(Guid.NewGuid(), Guid.NewGuid()));

        first.ShouldNotBe(second);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ACallerInNoTenantAndTheSystemContextOfNoTenantShareAPartitionNoTenantHas()
    {
        // Arrange: no caller at all, and a system context that belongs to no tenant (host start-up, platform lookups).
        var connectionType = new FileSystemConnectionType();

        // Act
        var none = connectionType.CachePartition(null);
        var system = connectionType.CachePartition(new SystemAuthenticationContext());

        // Assert: the one partition with an empty tenant, which no tenant's partition equals.
        none.ShouldBe(system);
        none.ShouldNotBe(connectionType.CachePartition(new StubAuthenticationContext(Guid.NewGuid(), Guid.NewGuid())));
        none.ShouldNotBe(connectionType.CachePartition(new SystemAuthenticationContext(Guid.NewGuid())));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ReportsANonEmptyPartitionRatherThanAnAbsentOne()
    {
        // Why this matters: an empty segment in a composed cache key reads as a bug and collides with
        // any other empty-partition producer. "No session-context concept" is a declared position with
        // a named member behind it, and the token it yields says so.
        new FileSystemConnectionType().CachePartition(null).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ReportsNoCacheCeilingForEveryCallerIncludingNone()
    {
        // Why this is asserted for FileSystem: it is the kind behind the ServerConfiguration tier, whose
        // gateway now caches (FDW-977). Reading the cache asks the kind for BOTH a partition and a ceiling,
        // and a kind that cannot answer FAILS the read rather than bypassing the cache, so every
        // server-tier read would fail. No session-context concept means nothing can go stale under a
        // caller whose identity did not change, so the ceiling is unbounded and only the command's own
        // duration limits an entry.
        var connectionType = new FileSystemConnectionType();

        connectionType.MaxCacheDuration(null).ShouldBe(TimeSpan.MaxValue);
        connectionType.MaxCacheDuration(new StubAuthenticationContext(Guid.NewGuid(), Guid.NewGuid())).ShouldBe(TimeSpan.MaxValue);
        connectionType.MaxCacheDuration(new SystemAuthenticationContext()).ShouldBe(TimeSpan.MaxValue);
    }

    private sealed class StubAuthenticationContext(Guid userId, Guid tenantId) : IAuthenticationContext
    {
        public string UserId { get; } = userId.ToString();

        public string Username => UserId;

        public IDictionary<string, object> Claims { get; } = new Dictionary<string, object>(StringComparer.Ordinal);

        public IEnumerable<string> Roles { get; } = [];

        public IEnumerable<string> Permissions { get; } = [];

        public bool IsAuthenticated => true;

        public SecurityMethodBase AuthenticationMethod => (SecurityMethodBase)SecurityMethods.ByName("None");

        public DateTimeOffset? ExpiresAt => null;

        public Guid? ActiveTenantId { get; } = tenantId;

        public Guid? ActiveOrgId => null;


        public bool IsSystemContext => false;
    }
}
