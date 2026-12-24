using Fdw.Services.Authentication.Abstractions.Security;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>The authentication context a trigger rig opens its views in: a plain holder, as the host's accessor is.</summary>
internal sealed class RigAccessor : IAuthenticationContextAccessor
{
    /// <inheritdoc />
    public IAuthenticationContext? Current { get; set; }
}
