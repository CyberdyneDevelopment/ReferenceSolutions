using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Windows integrated security.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldSqlAuthentications), "WindowsAuth")]
public sealed class WindowsAuthScaffoldSqlAuthentication : ScaffoldSqlAuthenticationBase
{
    /// <summary>Initializes a new instance of the <see cref="WindowsAuthScaffoldSqlAuthentication"/> class.</summary>
    public WindowsAuthScaffoldSqlAuthentication()
        : base("WindowsAuth")
    {
    }

    /// <inheritdoc/>
    public override void Apply(SqlConnectionStringBuilder builder, string user, string? password)
    {
        builder.IntegratedSecurity = true;
    }
}
