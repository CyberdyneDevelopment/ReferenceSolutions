using System;
using System.Collections.Generic;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.ReminderRuleDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class ReminderRuleDefinitionRow : IReminderRuleDefinition
{
    /// <summary>Initializes a new instance of the <see cref="ReminderRuleDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="name">The Name.</param>
    /// <param name="workflowCode">The code of the workflow the rule is of.</param>
    /// <param name="startsAt">The point the clock starts at.</param>
    /// <param name="endsAt">The point the clock ends at.</param>
    /// <param name="endsWhen">The application's code for what ends it.</param>
    /// <param name="daysAllowed">The days allowed.</param>
    /// <param name="repeatEveryDays">The days between repeats, or null.</param>
    /// <param name="channel">The channel a reminder goes by.</param>
    /// <param name="recipients">Who is reminded, in position order.</param>
    /// <param name="escalateAfterDays">The days after which it escalates, or null.</param>
    /// <param name="escalationRecipients">Who it escalates to, in position order.</param>
    internal ReminderRuleDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string name, string workflowCode, IWorkflowPoint startsAt, IWorkflowPoint endsAt, string endsWhen, int daysAllowed, int? repeatEveryDays, string channel, IReadOnlyList<IDefinitionPrincipal> recipients, int? escalateAfterDays, IReadOnlyList<IDefinitionPrincipal> escalationRecipients)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        Name = name;
        WorkflowCode = workflowCode;
        StartsAt = startsAt;
        EndsAt = endsAt;
        EndsWhen = endsWhen;
        DaysAllowed = daysAllowed;
        RepeatEveryDays = repeatEveryDays;
        Channel = channel;
        Recipients = recipients;
        EscalateAfterDays = escalateAfterDays;
        EscalationRecipients = escalationRecipients;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public string Code { get; }

    /// <inheritdoc/>
    public Guid? TenantId { get; }

    /// <inheritdoc/>
    public Guid? OrganizationId { get; }

    /// <inheritdoc/>
    public bool Locked { get; }

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public string WorkflowCode { get; }

    /// <inheritdoc/>
    public IWorkflowPoint StartsAt { get; }

    /// <inheritdoc/>
    public IWorkflowPoint EndsAt { get; }

    /// <inheritdoc/>
    public string EndsWhen { get; }

    /// <inheritdoc/>
    public int DaysAllowed { get; }

    /// <inheritdoc/>
    public int? RepeatEveryDays { get; }

    /// <inheritdoc/>
    public string Channel { get; }

    /// <inheritdoc/>
    public IReadOnlyList<IDefinitionPrincipal> Recipients { get; }

    /// <inheritdoc/>
    public int? EscalateAfterDays { get; }

    /// <inheritdoc/>
    public IReadOnlyList<IDefinitionPrincipal> EscalationRecipients { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a stored part that is not what its column says.</returns>
    internal static IGenericResult<IReminderRuleDefinition> From(SqlDataReader reader, ILogger logger)
    {
        var code = reader.GetString(reader.GetOrdinal("Code"));
        var stored = new DefinitionRowReader(logger, DefinitionKinds.ReminderRule, code);
        var startsAt = stored.Point(reader.GetString(reader.GetOrdinal("StartsAtKind")), reader.GetString(reader.GetOrdinal("StartsAtCode")), "StartsAt");
        if (startsAt.IsFailure || startsAt.Value is not { } start)
            return startsAt.ToNewResult<IReminderRuleDefinition>();

        var endsAt = stored.Point(reader.GetString(reader.GetOrdinal("EndsAtKind")), reader.GetString(reader.GetOrdinal("EndsAtCode")), "EndsAt");
        if (endsAt.IsFailure || endsAt.Value is not { } end)
            return endsAt.ToNewResult<IReminderRuleDefinition>();

        var recipients = stored.Principals(reader.StringOrNull("Recipients"), "Recipients");
        if (recipients.IsFailure)
            return recipients.ToNewResult<IReminderRuleDefinition>();

        var escalationRecipients = stored.Principals(reader.StringOrNull("EscalationRecipients"), "EscalationRecipients");
        if (escalationRecipients.IsFailure)
            return escalationRecipients.ToNewResult<IReminderRuleDefinition>();

        return GenericResult<IReminderRuleDefinition>.Success(new ReminderRuleDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            code,
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("Name")),
            reader.GetString(reader.GetOrdinal("WorkflowCode")),
            start,
            end,
            reader.GetString(reader.GetOrdinal("EndsWhen")),
            reader.GetInt32(reader.GetOrdinal("DaysAllowed")),
            reader.IntOrNull("RepeatEveryDays"),
            reader.GetString(reader.GetOrdinal("Channel")),
            [.. recipients.Value ?? []],
            reader.IntOrNull("EscalateAfterDays"),
            [.. escalationRecipients.Value ?? []]));
    }
}
