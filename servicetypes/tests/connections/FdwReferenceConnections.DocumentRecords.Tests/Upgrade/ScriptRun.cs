using System.Collections.Generic;

namespace FdwReferenceConnections.DocumentRecords.Tests.Upgrade;

/// <summary>What running an upgrade script told its operator (FDW-9101): the lines it printed and, when it stopped, the refusal SQL Server raised.</summary>
/// <param name="Messages">The lines the script printed, in order.</param>
/// <param name="Refusal">The message of the error that stopped the script, or null when it ran to its end.</param>
internal sealed record ScriptRun(IReadOnlyList<string> Messages, string? Refusal);
