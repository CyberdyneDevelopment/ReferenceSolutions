using System;
using System.Collections.Generic;

namespace FdwReferenceConnections.DocumentRecords.Tests.Upgrade;

/// <summary>
/// The statements a host of 1.8.0 ran against DocumentRecordsDb, as the reference-servicetypes 1.8.0 head (37c2b75c) wrote them, so a scenario can show what SQL Server does with
/// them on an upgraded database (FDW-9101). Each is wrapped only so it can run on its own: the requirement statement first makes the record node its foreign key needs.
/// </summary>
internal static class Release180Statements
{
    /// <summary>The statements by the words a scenario uses.</summary>
    internal static readonly IReadOnlyDictionary<string, string> ByWords = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // WriteStatements.cs:180 names no Status, and Status is NOT NULL with no default.
        ["saves a requirement"] =
            """
            DECLARE @o UNIQUEIDENTIFIER = NEWID(), @r UNIQUEIDENTIFIER = NEWID();
            INSERT INTO doc.RecordNode (Id, OrganizationId, Kind, Name) VALUES (@r, @o, N'Pole', N'Pole 7');
            INSERT INTO doc.RecordRequirement (Id, OrganizationId, RecordId, ExpectedDocumentType, SatisfiedBy) VALUES (NEWID(), @o, @r, N'Title', NULL);
            """,

        // WriteStatements.cs:210 names Recipient, the column FDW-9097.sql drops.
        ["records a reminder"] =
            """
            INSERT INTO doc.ReminderEntry (Id, OrganizationId, RequirementId, SentAt, Recipient)
            SELECT NEWID(), NEWID(), NEWID(), SYSDATETIMEOFFSET(), N'clerk@example.test'
             WHERE NOT EXISTS (SELECT 1 FROM doc.ReminderEntry WHERE Id = NEWID());
            """,

        // ReadStatements.cs:153 selects Recipient.
        ["lists reminders"] = "SELECT Id, RequirementId, SentAt, Recipient FROM doc.ReminderEntry;",

        // DefinitionStatements.cs:23 (with :57) names only columns an attribute still has, and ReadStatements.cs:135 names only columns a requirement of 1.8.0 had.
        ["reads attributes"] = "SELECT Id, Code, TenantId, OrganizationId, Locked, Name, DataType, AppliesTo FROM doc.AttributeDefinition;",
        ["reads requirements"] = "SELECT Id, RecordId, ExpectedDocumentType, SatisfiedBy FROM doc.RecordRequirement;",
    };
}
