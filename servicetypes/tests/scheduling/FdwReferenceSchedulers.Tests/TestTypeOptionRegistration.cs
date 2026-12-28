using System.Runtime.CompilerServices;
using Fdw.Configuration;
using Fdw.Data.Abstractions.Mappers.PocoMappers;

namespace FdwReferenceSchedulers.Tests;

/// <summary>Registers the row mapper a domain provider reads its rows with (FDW-10906).</summary>
/// <remarks>A type collection freezes when it is first read; a module initializer runs before any other code of the assembly.</remarks>
internal static class TestTypeOptionRegistration
{
    [ModuleInitializer]
    internal static void Register() => PocoMapperCollection.RegisterMember(new DomainConfigurationPocoMapper());
}
