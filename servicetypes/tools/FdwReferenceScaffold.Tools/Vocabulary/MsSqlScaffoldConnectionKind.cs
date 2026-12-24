using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Services.Connections.MsSql.Authentication;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>SQL Server, with its authentication types read off FDW.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldConnectionKinds), "MsSql")]
public sealed class MsSqlScaffoldConnectionKind : ScaffoldConnectionKindBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlScaffoldConnectionKind"/> class.</summary>
    public MsSqlScaffoldConnectionKind()
        : base("MsSql", 1, "SQL Server. Asks for server, database, port, login and how the password is supplied.")
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<(string Value, string Description)> AuthenticationOptions =>
        MsSqlAuthenticationTypes.All().Select(option => (option.Name, option.Description)).ToList();

    /// <inheritdoc/>
    public override bool RequiresSecret(string authenticationType) =>
        MsSqlAuthenticationTypes.All().Any(option => option.Name == authenticationType && option.RequiresSecret);
}
