using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Tests.Upgrade;

/// <summary>
/// How a scenario reads one kind of definition back through the DocumentRecord connection and writes its members as the cell text of a table (FDW-9101): an empty cell is a member
/// that is none, a list is its items between semicolons in position order, a principal is <c>Kind:value</c>.
/// </summary>
/// <param name="Read">Reads the definitions of the kind that a tenant sees.</param>
/// <param name="Describe">Writes a stored definition's members as cell text, by column.</param>
internal sealed record UpgradeRead(
    Func<MsSqlDocumentRecordConnection, Guid, CancellationToken, Task<IReadOnlyList<IScopedDefinition>>> Read,
    Func<IScopedDefinition, IReadOnlyDictionary<string, string>> Describe)
{
    /// <summary>The kinds an upgrade scenario reads, by the words it uses for them.</summary>
    internal static readonly IReadOnlyDictionary<string, UpgradeRead> ByWords = new Dictionary<string, UpgradeRead>(StringComparer.Ordinal)
    {
        ["attribute"] = new(
            async (connection, tenant, cancellationToken) => Definitions(await connection.Execute(new ReadAttributeDefinitionsCommand(tenant, null), cancellationToken).ConfigureAwait(false)),
            definition => Described((IAttributeDefinition)definition, stored => new Dictionary<string, string>
            {
                ["Name"] = stored.Name,
                ["DataType"] = stored.DataType,
                ["AppliesTo"] = stored.AppliesTo,
                ["Required"] = Text(stored.Required),
                ["Searchable"] = Text(stored.Searchable),
                ["Choices"] = string.Join("; ", stored.Choices.Select(choice => $"{choice.Code}={choice.Label}")),
                ["ChoicesFrom"] = Text(stored.ChoicesFrom),
            })),
        ["requirement rule"] = new(
            async (connection, tenant, cancellationToken) => Definitions(await connection.Execute(new ReadRequirementRuleDefinitionsCommand(tenant, null), cancellationToken).ConfigureAwait(false)),
            definition => Described((IRequirementRuleDefinition)definition, stored => new Dictionary<string, string>
            {
                ["RecordKind"] = stored.RecordKind,
                ["ExpectedDocumentType"] = stored.ExpectedDocumentType,
                ["Name"] = stored.Name,
                ["Assignee"] = Text(stored.Assignee),
                ["DueDays"] = Text(stored.DueDays),
                ["OpensAfter"] = Text(stored.OpensAfter),
            })),
        ["document type"] = new(
            async (connection, tenant, cancellationToken) => Definitions(await connection.Execute(new ReadDocumentTypeDefinitionsCommand(tenant, null), cancellationToken).ConfigureAwait(false)),
            definition => Described((IDocumentTypeDefinition)definition, stored => new Dictionary<string, string>
            {
                ["Name"] = stored.Name,
                ["Description"] = Text(stored.Description),
                ["Attributes"] = string.Join("; ", stored.Attributes.Select(attribute => attribute.AttributeCode)),
                ["Workflow"] = Text(stored.Workflow),
                ["Custodian"] = Text(stored.Custodian),
                ["Classification"] = Text(stored.Classification),
                ["HideAfterRecordedDays"] = Text(stored.HideAfterRecordedDays),
                ["PurgeAfterHiddenDays"] = Text(stored.PurgeAfterHiddenDays),
                ["CopyRules"] = string.Join("; ", stored.CopyRules.Select(rule => $"{rule.FromRecordAttribute}>{rule.ToDocumentAttribute}")),
                ["SettingsJson"] = Text(stored.SettingsJson),
            })),
        ["workflow stage"] = new(
            async (connection, tenant, cancellationToken) => Definitions(await connection.Execute(new ReadWorkflowStageDefinitionsCommand(tenant, null), cancellationToken).ConfigureAwait(false)),
            definition => Described((IWorkflowStageDefinition)definition, stored => new Dictionary<string, string>
            {
                ["Name"] = stored.Name,
                ["DocumentType"] = stored.DocumentType,
                ["Order"] = Text(stored.Order),
                ["Workflow"] = Text(stored.Workflow),
                ["DaysAllowed"] = Text(stored.DaysAllowed),
                ["ApprovedBy"] = Text(stored.ApprovedBy),
                ["Marks"] = Text(stored.Marks),
            })),
    };

    private static IReadOnlyList<IScopedDefinition> Definitions<T>(IGenericResult<IReadOnlyList<T>> result)
        where T : IScopedDefinition
    {
        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        return [.. result.Value.ShouldNotBeNull().Select(item => (IScopedDefinition)item)];
    }

    private static IReadOnlyDictionary<string, string> Described<T>(T stored, Func<T, Dictionary<string, string>> columns) => columns(stored);

    private static string Text(string? value) => value ?? string.Empty;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(bool value) => value ? "true" : "false";

    private static string Text(IDefinitionPrincipal? value) => value is null ? string.Empty : $"{value.Kind.Name}:{value.Value}";
}
