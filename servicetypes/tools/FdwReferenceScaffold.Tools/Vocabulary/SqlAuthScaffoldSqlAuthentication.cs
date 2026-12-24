using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>A SQL login: the user and the password.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldSqlAuthentications), "SqlAuth")]
public sealed class SqlAuthScaffoldSqlAuthentication : ScaffoldSqlAuthenticationBase
{
    /// <summary>Initializes a new instance of the <see cref="SqlAuthScaffoldSqlAuthentication"/> class.</summary>
    public SqlAuthScaffoldSqlAuthentication()
        : base("SqlAuth")
    {
    }

    /// <inheritdoc/>
    public override void Apply(SqlConnectionStringBuilder builder, string user, string? password)
    {
        builder.UserID = user;
        builder.Password = password;
    }
}
