using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Outbound;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>A list of allowed addresses that lists every address, for tests of what a connection does once the address is allowed (FDW-9221).</summary>
internal sealed class AllowEveryAddress : IOutboundAddressPolicy
{
    /// <inheritdoc />
    public Task<IGenericResult> Check(Uri address, CancellationToken cancellationToken = default)
        => Task.FromResult(GenericResult.Success());

    /// <inheritdoc />
    public IGenericResult CheckBound(Uri connectionAddress, Uri requested)
        => GenericResult.Success();
}
