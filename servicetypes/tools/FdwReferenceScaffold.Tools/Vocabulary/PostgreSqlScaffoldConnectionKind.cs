using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Services.Connections.PostgreSql.Authentication;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>PostgreSQL, with its authentication types read off FDW.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldConnectionKinds), "PostgreSql")]
public sealed class PostgreSqlScaffoldConnectionKind : ScaffoldConnectionKindBase
{
    /// <summary>Initializes a new instance of the <see cref="PostgreSqlScaffoldConnectionKind"/> class.</summary>
    public PostgreSqlScaffoldConnectionKind()
        : base("PostgreSql", 2, "PostgreSQL. Same details as SQL Server.")
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<(string Value, string Description)> AuthenticationOptions =>
        PostgreSqlAuthenticationTypes.All().Select(option => (option.Name, option.Description)).ToList();

    /// <inheritdoc/>
    public override bool RequiresSecret(string authenticationType) =>
        PostgreSqlAuthenticationTypes.All().Any(option => option.Name == authenticationType && option.RequiresSecret);
}
