using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The type the wizard's SQL Server authentication collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class ScaffoldSqlAuthenticationBase : TypeOptionBase<ScaffoldSqlAuthenticationBase>, IScaffoldSqlAuthentication
{
    /// <summary>Initializes the authentication with the name of the authentication type.</summary>
    /// <param name="name">The authentication type's name.</param>
    protected ScaffoldSqlAuthenticationBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public abstract void Apply(SqlConnectionStringBuilder builder, string user, string? password);
}
