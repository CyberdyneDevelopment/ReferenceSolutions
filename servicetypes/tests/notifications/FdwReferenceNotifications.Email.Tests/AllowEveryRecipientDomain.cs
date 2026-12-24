using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Outbound;

namespace FdwReferenceNotifications.Email.Tests;

/// <summary>A list of allowed recipient domains that lists every domain, for tests of what a channel does once the recipient is allowed (FDW-9245).</summary>
internal sealed class AllowEveryRecipientDomain : IRecipientDomainPolicy
{
    /// <inheritdoc />
    public Task<IGenericResult> Check(string recipient, CancellationToken cancellationToken = default)
        => Task.FromResult(GenericResult.Success());
}
