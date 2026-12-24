using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Tests.Scenarios;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Definitions;

/// <summary>
/// The steps of DocumentDefinitionKinds.feature (FDW-9096): record kinds, link kinds, workflows and requirement rules go through the DocumentRecord connection to a real SQL Server.
/// A kind in an example is one of the three named kinds; each has a row of its own type and a read command here.
/// </summary>
[Binding]
internal sealed class DocumentDefinitionKindSteps
{
    private const string Pending = "a scenario step ran before its Given";

    private static readonly IReadOnlyDictionary<string, KindAccess> Kinds = new Dictionary<string, KindAccess>(StringComparer.Ordinal)
    {
        [DefinitionKinds.RecordKind] = new(
            (id, code, tenant, organization, name) => new RecordKindDefinitionRow(id, code, tenant, organization, false, name),
            async (connection, tenant, organization, cancellationToken) => Described(
                await connection.Execute<IReadOnlyList<IRecordKindDefinition>>(new ReadRecordKindDefinitionsCommand(tenant, organization), cancellationToken).ConfigureAwait(false),
                found => (found.Code, found.Name))),
        [DefinitionKinds.LinkKind] = new(
            (id, code, tenant, organization, name) => new LinkKindDefinitionRow(id, code, tenant, organization, false, name),
            async (connection, tenant, organization, cancellationToken) => Described(
                await connection.Execute<IReadOnlyList<ILinkKindDefinition>>(new ReadLinkKindDefinitionsCommand(tenant, organization), cancellationToken).ConfigureAwait(false),
                found => (found.Code, found.Name))),
        [DefinitionKinds.Workflow] = new(
            (id, code, tenant, organization, name) => new WorkflowDefinitionRow(id, code, tenant, organization, false, name, null),
            async (connection, tenant, organization, cancellationToken) => Described(
                await connection.Execute<IReadOnlyList<IWorkflowDefinition>>(new ReadWorkflowDefinitionsCommand(tenant, organization), cancellationToken).ConfigureAwait(false),
                found => (found.Code, found.Name))),
    };

    private MsSqlDocumentRecordConnection? _connection;
    private Guid _tenant;
    private Guid _organization;
    private Guid _otherTenant;
    private readonly Dictionary<string, Guid> _ids = new(StringComparer.Ordinal);
    private IGenericResult? _refusal;

    private MsSqlDocumentRecordConnection Connection => _connection ?? throw new InvalidOperationException(Pending);

    [Given("a DocumentRecordsDb on SQL Server for the definition kinds and a tenant and an organization of its own")]
    public void ADatabase()
    {
        ScratchDocumentRecordsDb.Require();
        _connection = ScratchDocumentRecordsDb.Connect();
        _tenant = Guid.CreateVersion7();
        _organization = Guid.CreateVersion7();
        _otherTenant = Guid.CreateVersion7();
    }

    [Given("the {word} definition {string} is saved for the tenant as {string}")]
    [When("the {word} definition {string} is saved for the tenant as {string}")]
    public async Task SaveForTenant(string kind, string code, string name) => await SaveKind(kind, code, name, null, again: false).ConfigureAwait(false);

    [When("the {word} definition {string} is saved for the organization as {string}")]
    public async Task SaveForOrganization(string kind, string code, string name) => await SaveKind(kind, code, name, _organization, again: false).ConfigureAwait(false);

    [When("the {word} definition {string} is saved again for the tenant as {string}")]
    public async Task SaveAgainForTenant(string kind, string code, string name) => await SaveKind(kind, code, name, null, again: true).ConfigureAwait(false);

    [When("the workflow {string} is saved for the tenant with the description {string}")]
    public async Task SaveWorkflowDescribed(string code, string description) => await SaveWorkflow(code, description).ConfigureAwait(false);

    [When("the workflow {string} is saved for the tenant with no description")]
    public async Task SaveWorkflowPlain(string code) => await SaveWorkflow(code, null).ConfigureAwait(false);

    [Given("the requirement rule {string} is saved for the tenant with")]
    [When("the requirement rule {string} is saved for the tenant with")]
    public async Task SaveRuleForTenant(string code, DataTable table) => await SaveRule(code, table, null, again: false).ConfigureAwait(false);

    [When("the requirement rule {string} is saved for the organization with")]
    public async Task SaveRuleForOrganization(string code, DataTable table) => await SaveRule(code, table, _organization, again: false).ConfigureAwait(false);

    [When("the requirement rule {string} is saved again for the tenant with")]
    public async Task SaveRuleAgain(string code, DataTable table) => await SaveRule(code, table, null, again: true).ConfigureAwait(false);

    [When("the {word} definition {string} is removed from the tenant")]
    public async Task Remove(string kind, string code)
    {
        var removed = await Connection.Execute<bool>(new RemoveDocumentDefinitionCommand(kind, _tenant, null, IdOf(code)), CancellationToken.None).ConfigureAwait(false);
        _refusal = removed.IsFailure ? removed : null;
        if (removed.IsSuccess)
            removed.Value.ShouldBeTrue();
    }

    [When("the requirement rule {string} is removed from the tenant")]
    public async Task RemoveRule(string code) => await Remove(DefinitionKinds.RequirementRule, code).ConfigureAwait(false);

    [Given("a requirement rule {string} stored with the assignee kind {string}")]
    public async Task RuleStoredWithKind(string code, string kind)
    {
        ScratchDocumentRecordsDb.Require();
        await ScratchDocumentRecordsDb.Exec(
            "INSERT INTO doc.RequirementRuleDefinition (Id, Code, TenantId, OrganizationId, Locked, RecordKind, ExpectedDocumentType, Name, AssigneeKind, AssigneeValue) "
            + $"VALUES (NEWID(), '{code}', '{_tenant}', NULL, 0, 'Pole', 'Title', '{code}', '{kind}', 'anyone')").ConfigureAwait(false);
    }

    [When("the tenant's requirement rules are read")]
    public async Task ReadRules()
    {
        var read = await Connection.Execute<IReadOnlyList<IRequirementRuleDefinition>>(new ReadRequirementRuleDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        _refusal = read.IsFailure ? read : null;
    }

    [Then("the definition is refused as DocumentDefinitionBodyInvalid")]
    public void SaveRefused() => Refused("DocumentDefinitionBodyInvalid");

    [Then("the definition read is refused as DocumentDefinitionBodyInvalid")]
    public void ReadRefused() => Refused("DocumentDefinitionBodyInvalid");

    [Then("the definition removal is refused as DocumentDefinitionNotFound")]
    public void RemovalRefused() => Refused("DocumentDefinitionNotFound");

    [Then("the organization finds the {word} definitions {string}")]
    public async Task OrganizationReads(string kind, string codes) => (await Read(kind, _tenant, _organization).ConfigureAwait(false)).Select(found => found.Code).ShouldBe(Split(codes));

    [Then("the tenant finds the {word} definitions {string}")]
    public async Task TenantReads(string kind, string codes) => (await Read(kind, _tenant, null).ConfigureAwait(false)).Select(found => found.Code).ShouldBe(Split(codes));

    [Then("another tenant finds the {word} definitions {string}")]
    public async Task OtherTenantReads(string kind, string codes) => (await Read(kind, _otherTenant, null).ConfigureAwait(false)).Select(found => found.Code).ShouldBe(Split(codes));

    [Then("the tenant finds the {word} definition {string} named {string}")]
    public async Task TenantReadsNamed(string kind, string code, string name) =>
        (await Read(kind, _tenant, null).ConfigureAwait(false)).Single(found => string.Equals(found.Code, code, StringComparison.Ordinal)).Name.ShouldBe(name);

    [Then("the tenant finds the workflow {string} with the description {string}")]
    public async Task WorkflowDescribed(string code, string description) => (await ReadWorkflow(code).ConfigureAwait(false)).Description.ShouldBe(description);

    [Then("the tenant finds the workflow {string} with no description")]
    public async Task WorkflowNotDescribed(string code) => (await ReadWorkflow(code).ConfigureAwait(false)).Description.ShouldBeNull();

    [Then("the tenant finds {int} requirement rule definitions")]
    public async Task TenantReadsRules(int count) => (await RulesAt(null).ConfigureAwait(false)).Count.ShouldBe(count);

    [Then("the organization finds {int} requirement rule definitions")]
    public async Task OrganizationReadsRules(int count) => (await RulesAt(_organization).ConfigureAwait(false)).Count.ShouldBe(count);

    [Then("the tenant finds the requirement rule {string} with")]
    public async Task RuleHolds(string code, DataTable table)
    {
        var rule = (await RulesAt(null).ConfigureAwait(false)).Single(found => string.Equals(found.Code, code, StringComparison.Ordinal));
        var expected = table.Rows[0];
        rule.Name.ShouldBe(expected["Name"]);
        rule.RecordKind.ShouldBe(expected["RecordKind"]);
        rule.ExpectedDocumentType.ShouldBe(expected["ExpectedDocumentType"]);
        (rule.Assignee is null ? string.Empty : $"{rule.Assignee.Kind.Name}:{rule.Assignee.Value}").ShouldBe(expected["Assignee"]);
        (rule.DueDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).ShouldBe(expected["DueDays"]);
        (rule.OpensAfter ?? string.Empty).ShouldBe(expected["OpensAfter"]);
    }

    private static string[] Split(string codes) => codes.Length == 0 ? [] : codes.Split(',');

    private static IReadOnlyList<(string Code, string Name)> Described<T>(IGenericResult<IReadOnlyList<T>> read, Func<T, (string Code, string Name)> describe)
    {
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return [.. read.Value.ShouldNotBeNull().Select(describe)];
    }

    private Guid IdOf(string code) => _ids.TryGetValue(code, out var id) ? id : throw new InvalidOperationException($"the definition '{code}' was never saved in this scenario");

    private async Task<IReadOnlyList<(string Code, string Name)>> Read(string kind, Guid tenant, Guid? organization) =>
        await Kinds[kind].Read(Connection, tenant, organization, CancellationToken.None).ConfigureAwait(false);

    private async Task SaveKind(string kind, string code, string name, Guid? organization, bool again)
    {
        var id = again ? IdOf(code) : Guid.CreateVersion7();
        _ids[code] = id;
        var saved = await Connection.Execute<bool>(new SaveDocumentDefinitionCommand(kind, Kinds[kind].Make(id, code, _tenant, organization, name)), CancellationToken.None).ConfigureAwait(false);
        _refusal = saved.IsFailure ? saved : null;
        if (name.Trim().Length > 0)
            saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
    }

    private async Task SaveWorkflow(string code, string? description)
    {
        var id = Guid.CreateVersion7();
        _ids[code] = id;
        var saved = await Connection.Execute<bool>(
            new SaveDocumentDefinitionCommand(DefinitionKinds.Workflow, new WorkflowDefinitionRow(id, code, _tenant, null, false, code, description)), CancellationToken.None).ConfigureAwait(false);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
    }

    private async Task SaveRule(string code, DataTable table, Guid? organization, bool again)
    {
        var row = table.Rows[0];
        var id = again ? IdOf(code) : Guid.CreateVersion7();
        _ids[code] = id;
        var assignee = row["Assignee"].Length == 0 ? null : AssigneeOf(row["Assignee"]);
        var saved = await Connection.Execute<bool>(
            new SaveDocumentDefinitionCommand(
                DefinitionKinds.RequirementRule,
                new RequirementRuleDefinitionRow(
                    id, code, _tenant, organization, false, row["RecordKind"], row["ExpectedDocumentType"], row["Name"], assignee,
                    row["DueDays"].Length == 0 ? null : int.Parse(row["DueDays"], CultureInfo.InvariantCulture),
                    row["OpensAfter"].Length == 0 ? null : row["OpensAfter"])),
            CancellationToken.None).ConfigureAwait(false);
        _refusal = saved.IsFailure ? saved : null;
        if (row["Name"].Trim().Length > 0)
            saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
    }

    private static IDefinitionPrincipal AssigneeOf(string text)
    {
        var parts = text.Split(':');
        return new PrincipalValue(PrincipalKinds.ByName(parts[0]), parts[1]);
    }

    private async Task<IWorkflowDefinition> ReadWorkflow(string code)
    {
        var read = await Connection.Execute<IReadOnlyList<IWorkflowDefinition>>(new ReadWorkflowDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return read.Value.ShouldNotBeNull().Single(found => string.Equals(found.Code, code, StringComparison.Ordinal));
    }

    private async Task<IReadOnlyList<IRequirementRuleDefinition>> RulesAt(Guid? organization)
    {
        var read = await Connection.Execute<IReadOnlyList<IRequirementRuleDefinition>>(new ReadRequirementRuleDefinitionsCommand(_tenant, organization), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return read.Value.ShouldNotBeNull();
    }

    private void Refused(string code)
    {
        _refusal.ShouldNotBeNull();
        _refusal.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName(code));
    }

    private sealed record KindAccess(
        Func<Guid, string, Guid, Guid?, string, IScopedDefinition> Make,
        Func<MsSqlDocumentRecordConnection, Guid, Guid?, CancellationToken, Task<IReadOnlyList<(string Code, string Name)>>> Read);
}
