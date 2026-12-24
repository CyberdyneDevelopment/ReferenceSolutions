using Fdw.Services.Authentication.Abstractions.Security;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>Holds who the host's current request is signed in as, as the ambient authentication context does.</summary>
internal sealed class CallerAccessor : IAuthenticationContextAccessor
{
    /// <inheritdoc />
    public IAuthenticationContext? Current { get; set; }
}
