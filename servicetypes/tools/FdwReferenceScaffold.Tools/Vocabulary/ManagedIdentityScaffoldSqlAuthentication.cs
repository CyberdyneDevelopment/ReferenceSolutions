using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The host's managed identity.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldSqlAuthentications), "ManagedIdentity")]
public sealed class ManagedIdentityScaffoldSqlAuthentication : ScaffoldSqlAuthenticationBase
{
    /// <summary>Initializes a new instance of the <see cref="ManagedIdentityScaffoldSqlAuthentication"/> class.</summary>
    public ManagedIdentityScaffoldSqlAuthentication()
        : base("ManagedIdentity")
    {
    }

    /// <inheritdoc/>
    public override void Apply(SqlConnectionStringBuilder builder, string user, string? password)
    {
        builder.Authentication = SqlAuthenticationMethod.ActiveDirectoryManagedIdentity;
    }
}
