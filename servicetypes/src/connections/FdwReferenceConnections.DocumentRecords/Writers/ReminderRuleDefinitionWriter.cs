using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the reminder rules, with their recipients and escalation recipients (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "ReminderRule")]
public sealed class ReminderRuleDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="ReminderRuleDefinitionWriter"/> class.</summary>
    public ReminderRuleDefinitionWriter()
        : base(DefinitionKinds.ReminderRule, "doc.ReminderRuleDefinition", ("doc.ReminderRuleRecipient", "ReminderRuleDefinitionId"), ("doc.ReminderRuleEscalationRecipient", "ReminderRuleDefinitionId"))
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IReminderRuleDefinition stated)
            return WrongType(definition, "IReminderRuleDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name)
            .Column("WorkflowCode", stated.WorkflowCode)
            .Point("StartsAtKind", "StartsAtCode", stated.StartsAt)
            .Point("EndsAtKind", "EndsAtCode", stated.EndsAt)
            .Column("EndsWhen", stated.EndsWhen)
            .Column("DaysAllowed", stated.DaysAllowed)
            .Column("RepeatEveryDays", stated.RepeatEveryDays)
            .Column("Channel", stated.Channel)
            .Column("EscalateAfterDays", stated.EscalateAfterDays)
            .Children(
                "doc.ReminderRuleRecipient",
                "ReminderRuleDefinitionId",
                ["Kind", "Value"],
                [.. stated.Recipients.Select(recipient => new object?[] { recipient.Kind.Name, recipient.Value })])
            .Children(
                "doc.ReminderRuleEscalationRecipient",
                "ReminderRuleDefinitionId",
                ["Kind", "Value"],
                [.. stated.EscalationRecipients.Select(recipient => new object?[] { recipient.Kind.Name, recipient.Value })]));
    }
}
