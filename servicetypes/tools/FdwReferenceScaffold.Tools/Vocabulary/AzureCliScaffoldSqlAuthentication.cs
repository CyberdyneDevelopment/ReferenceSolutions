using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The Azure CLI sign-in, through the default credential chain.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldSqlAuthentications), "AzureCli")]
public sealed class AzureCliScaffoldSqlAuthentication : ScaffoldSqlAuthenticationBase
{
    /// <summary>Initializes a new instance of the <see cref="AzureCliScaffoldSqlAuthentication"/> class.</summary>
    public AzureCliScaffoldSqlAuthentication()
        : base("AzureCli")
    {
    }

    /// <inheritdoc/>
    public override void Apply(SqlConnectionStringBuilder builder, string user, string? password)
    {
        builder.Authentication = SqlAuthenticationMethod.ActiveDirectoryDefault;
    }
}
