namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A recipient as the child-row JSON of a reminder read carries it (FDW-9096).</summary>
/// <param name="Recipient">The recipient's address.</param>
internal sealed record StoredRecipient(string Recipient);
