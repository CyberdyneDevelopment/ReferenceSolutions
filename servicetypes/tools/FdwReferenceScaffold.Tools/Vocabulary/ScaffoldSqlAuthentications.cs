using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The authentication types of the SQL Server connection the wizard can try (SqlAuth, ManagedIdentity, EntraId, AzureCli, WindowsAuth), found by name.</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(ScaffoldSqlAuthenticationBase), typeof(IScaffoldSqlAuthentication), typeof(ScaffoldSqlAuthentications))]
public abstract partial class ScaffoldSqlAuthentications : TypeCollectionBase<ScaffoldSqlAuthenticationBase, IScaffoldSqlAuthentication>
{
}
