using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fdw.Commands.Data.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>The tables a maintenance command lists, as the rows of a <c>VALUES</c> clause whose values are parameters (FDW-10372).</summary>
internal static class RequestedTables
{
    /// <summary>Writes the clause: <c>(VALUES (@Path0, @Name0), (@Path1, @Name1))</c>.</summary>
    /// <param name="tables">The tables; at least one.</param>
    /// <returns>The clause.</returns>
    public static string Clause(IReadOnlyList<MaintainedObject> tables) =>
        $"(VALUES {string.Join(", ", tables.Select((_, at) => string.Create(CultureInfo.InvariantCulture, $"(@Path{at}, @Name{at})")))})";

    /// <summary>Lists the values of the clause.</summary>
    /// <param name="tables">The tables.</param>
    /// <returns>Two parameters for each table.</returns>
    public static IEnumerable<ScriptParameter> Values(IReadOnlyList<MaintainedObject> tables) =>
        tables.SelectMany((table, at) => new[]
        {
            new ScriptParameter(string.Create(CultureInfo.InvariantCulture, $"Path{at}"), table.Path),
            new ScriptParameter(string.Create(CultureInfo.InvariantCulture, $"Name{at}"), table.Name),
        });
}
