using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Entra ID, through the default credential chain.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldSqlAuthentications), "EntraId")]
public sealed class EntraIdScaffoldSqlAuthentication : ScaffoldSqlAuthenticationBase
{
    /// <summary>Initializes a new instance of the <see cref="EntraIdScaffoldSqlAuthentication"/> class.</summary>
    public EntraIdScaffoldSqlAuthentication()
        : base("EntraId")
    {
    }

    /// <inheritdoc/>
    public override void Apply(SqlConnectionStringBuilder builder, string user, string? password)
    {
        builder.Authentication = SqlAuthenticationMethod.ActiveDirectoryDefault;
    }
}
