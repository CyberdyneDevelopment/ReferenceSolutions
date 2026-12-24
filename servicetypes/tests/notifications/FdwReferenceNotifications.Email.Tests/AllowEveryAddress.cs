using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Outbound;

namespace FdwReferenceNotifications.Email.Tests;

/// <summary>A list of allowed addresses that lists every address, for tests of what a channel does once the address is allowed (FDW-9245).</summary>
internal sealed class AllowEveryAddress : IOutboundAddressPolicy
{
    /// <inheritdoc />
    public Task<IGenericResult> Check(Uri address, CancellationToken cancellationToken = default)
        => Task.FromResult(GenericResult.Success());

    /// <inheritdoc />
    public IGenericResult CheckBound(Uri connectionAddress, Uri requested)
        => GenericResult.Success();
}
