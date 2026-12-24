using Fdw.Collections;
using Microsoft.Data.SqlClient;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>How an authentication type of the SQL Server connection signs in when the wizard tries the connection it was given.</summary>
public interface IScaffoldSqlAuthentication : ITypeOption<int, IScaffoldSqlAuthentication>
{
    /// <summary>Sets what the authentication type needs on the connection string.</summary>
    /// <param name="builder">The connection string being built.</param>
    /// <param name="user">The database login.</param>
    /// <param name="password">The password, when one was resolved.</param>
    void Apply(SqlConnectionStringBuilder builder, string user, string? password);
}
