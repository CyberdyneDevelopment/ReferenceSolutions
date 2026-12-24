using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Fdw.Web.RestEndpoints.Security;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>Registers this project's host endpoint check, once per test process.</summary>
/// <remarks>
/// The registration generator registers the options of the assemblies a host references, never those of the assembly it runs in (FDW-3541), so
/// <see cref="HostEndpointCheck"/> is not in <see cref="EndpointCheckTypes"/> unless this assembly puts it there. The collection freezes on its
/// first read; a module initializer runs when this assembly loads, before any scenario can read it.
/// </remarks>
[ExcludeFromCodeCoverage]
internal static class HostEndpointCheckRegistration
{
    [ModuleInitializer]
    internal static void Register() => EndpointCheckTypes.RegisterMember(new HostEndpointCheck());
}
