using Fdw.Commands.Data.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>The SQL that finds the tables of a maintenance command in a PostgreSQL catalog (FDW-10372).</summary>
internal static class PostgreSqlMaintainedTables
{
    /// <summary>
    /// Writes the common table expression <c>wanted (path, name, oid, relkind)</c>. A listed table that does not exist has a null <c>oid</c>.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns>The expression, with its <c>WITH</c>.</returns>
    public static string Expression(TableMaintenanceCommandBase command) => command.AllTables
        ? """
          WITH wanted (path, name, oid, relkind) AS (
              SELECT n.nspname::text, c.relname::text, c.oid, c.relkind
              FROM pg_class AS c
              JOIN pg_namespace AS n ON n.oid = c.relnamespace
              WHERE c.relkind = 'r' AND c.relpersistence <> 't'
                AND n.nspname <> 'information_schema' AND n.nspname !~ '^pg_')
          """
        : $"""
          WITH wanted (path, name, oid, relkind) AS (
              SELECT r.path, r.name, c.oid, c.relkind
              FROM {RequestedTables.Clause(command.Tables)} AS r (path, name)
              LEFT JOIN pg_namespace AS n ON n.nspname = r.path
              LEFT JOIN pg_class AS c ON c.relnamespace = n.oid AND c.relname = r.name AND c.relkind IN ('r', 'p'))
          """;
}
