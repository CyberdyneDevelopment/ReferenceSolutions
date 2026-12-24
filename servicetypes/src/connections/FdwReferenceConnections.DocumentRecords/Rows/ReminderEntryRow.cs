using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fdw.Documents.Records.Abstractions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.ReminderEntry with its doc.ReminderRecipient rows (FDW-3731, FDW-9096).</summary>
internal sealed class ReminderEntryRow : IReminderEntry
{
    /// <summary>Initializes a new instance of the <see cref="ReminderEntryRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="requirementId">The requirement it is about, or null.</param>
    /// <param name="documentId">The document it is about, or null.</param>
    /// <param name="ruleId">The reminder rule that sent it, or null when it was sent by hand.</param>
    /// <param name="ruleName">The name of the rule, as it was when sent.</param>
    /// <param name="level">The level of the reminder.</param>
    /// <param name="channel">The channel it went by.</param>
    /// <param name="recipients">Who it went to, in position order.</param>
    /// <param name="sentAt">When it was sent.</param>
    /// <param name="delivered">Whether it was delivered.</param>
    /// <param name="note">The note, or null.</param>
    internal ReminderEntryRow(
        Guid id,
        Guid? requirementId,
        Guid? documentId,
        Guid? ruleId,
        string ruleName,
        string level,
        string channel,
        IReadOnlyList<string> recipients,
        DateTimeOffset sentAt,
        bool delivered,
        string? note)
    {
        Id = id;
        RequirementId = requirementId;
        DocumentId = documentId;
        RuleId = ruleId;
        RuleName = ruleName;
        Level = level;
        Channel = channel;
        Recipients = recipients;
        SentAt = sentAt;
        Delivered = delivered;
        Note = note;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public Guid? RequirementId { get; }

    /// <inheritdoc/>
    public Guid? DocumentId { get; }

    /// <inheritdoc/>
    public Guid? RuleId { get; }

    /// <inheritdoc/>
    public string RuleName { get; }

    /// <inheritdoc/>
    public string Level { get; }

    /// <inheritdoc/>
    public string Channel { get; }

    /// <inheritdoc/>
    public IReadOnlyList<string> Recipients { get; }

    /// <inheritdoc/>
    public DateTimeOffset SentAt { get; }

    /// <inheritdoc/>
    public bool Delivered { get; }

    /// <inheritdoc/>
    public string? Note { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a recipient list that is not what its subquery returns.</returns>
    internal static IGenericResult<IReminderEntry> From(SqlDataReader reader, ILogger logger)
    {
        var id = reader.GetGuid(reader.GetOrdinal("Id"));
        var recipients = new DefinitionRowReader(logger, "ReminderEntry", id.ToString("D", CultureInfo.InvariantCulture)).Items<StoredRecipient>(reader.StringOrNull("Recipients"), "Recipients");
        if (recipients.IsFailure || recipients.Value is not { } stored)
            return recipients.ToNewResult<IReminderEntry>();

        return GenericResult<IReminderEntry>.Success(new ReminderEntryRow(
            id,
            reader.GuidOrNull("RequirementId"),
            reader.GuidOrNull("DocumentId"),
            reader.GuidOrNull("RuleId"),
            reader.GetString(reader.GetOrdinal("RuleName")),
            reader.GetString(reader.GetOrdinal("Level")),
            reader.GetString(reader.GetOrdinal("Channel")),
            [.. stored.Select(recipient => recipient.Recipient)],
            reader.GetDateTimeOffset(reader.GetOrdinal("SentAt")),
            reader.GetBoolean(reader.GetOrdinal("Delivered")),
            reader.StringOrNull("Note")));
    }
}
