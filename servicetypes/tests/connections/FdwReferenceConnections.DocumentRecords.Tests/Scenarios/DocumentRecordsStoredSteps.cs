using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Links;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Scenarios;

/// <summary>
/// The steps of DocumentRecordsStored.feature (FDW-9096): the commands go through the DocumentRecord connection to a real SQL Server, and what
/// is read comes back through the same connection, so a column or a table the statements name wrongly fails here.
/// </summary>
[Binding]
internal sealed class DocumentRecordsStoredSteps
{
    private const string Pending = "a scenario step ran before its Given";

    private MsSqlDocumentRecordConnection? _connection;
    private Guid _tenant;
    private Guid _organization;
    private long _revision;
    private Guid _documentTypeId;
    private Guid _unknownId;
    private Guid _requirementId;
    private Guid _recordId;
    private Guid _ruleId;
    private long _revisionBeforeLastMove;
    private Guid _workspaceId;
    private Guid _linkedDocumentId;
    private readonly ScenarioRefusal _refusals;
    private IReminderEntry? _reminder;
    private IReadOnlyList<IWorkflowStageDefinition> _stages = [];

    public DocumentRecordsStoredSteps(ScenarioRefusal refusals) => _refusals = refusals;

    private MsSqlDocumentRecordConnection Connection => _connection ?? throw new InvalidOperationException(Pending);

    [Given("a DocumentRecordsDb on SQL Server and a tenant and an organization of its own")]
    public void ADatabase()
    {
        ScratchDocumentRecordsDb.Require();
        _connection = ScratchDocumentRecordsDb.Connect();
        _tenant = Guid.CreateVersion7();
        _organization = Guid.CreateVersion7();
        _documentTypeId = Guid.CreateVersion7();
    }

    [Given("the document type {string} is saved with the attributes {string} and the copy rule {string} to {string}")]
    [When("the document type {string} is saved with the attributes {string} and the copy rule {string} to {string}")]
    public async Task SaveDocumentType(string code, string attributes, string from, string to) =>
        await Save(DefinitionKinds.DocumentType, DocumentType(code, attributes, [new DocumentTypeCopyRuleValue(from, to)])).ConfigureAwait(false);

    [When("the document type {string} is saved again with the attributes {string} and no copy rule")]
    public async Task SaveDocumentTypeAgain(string code, string attributes) =>
        await Save(DefinitionKinds.DocumentType, DocumentType(code, attributes, [])).ConfigureAwait(false);

    [When("the document type {string} is removed")]
    public async Task RemoveDocumentType(string code)
    {
        code.ShouldNotBeNullOrWhiteSpace();
        var removed = await Connection.Execute<bool>(
            new RemoveDocumentDefinitionCommand(DefinitionKinds.DocumentType, _tenant, null, _documentTypeId), CancellationToken.None).ConfigureAwait(false);
        _refusals.Refusal = removed.IsFailure ? removed : null;
        if (removed.IsSuccess)
            removed.Value.ShouldBeTrue();
    }

    [When("the document type of an unknown id is removed from the tenant")]
    public async Task RemoveUnknownFromTenant() => await RemoveUnknown(null).ConfigureAwait(false);

    [When("the document type of an unknown id is removed from the organization")]
    public async Task RemoveUnknownFromOrganization() => await RemoveUnknown(_organization).ConfigureAwait(false);

    [Then("the refusal states the kind {string}, the unknown id and the tenant and no organization")]
    public void RefusalStatesTenantLevel(string kind) => RefusalStates(kind, null);

    [Then("the refusal states the kind {string}, the unknown id and the tenant and the organization")]
    public void RefusalStatesOrganizationLevel(string kind) => RefusalStates(kind, _organization);

    [When("the attribute {string} is saved with the choices {string}")]
    public async Task SaveAttribute(string code, string choices) =>
        await Save(
            DefinitionKinds.Attribute,
            new AttributeDefinitionRow(
                Guid.CreateVersion7(), code, _tenant, null, false, code, "String", "Document", false, false,
                [.. Pairs(choices).Select(choice => new AttributeChoiceValue(choice.Key, choice.Value))], null)).ConfigureAwait(false);

    [When("the stage {string} of the document type {string} is saved with the approver {string}")]
    public async Task SaveStage(string code, string documentType, string approver) =>
        await Save(
            DefinitionKinds.WorkflowStage,
            new WorkflowStageDefinitionRow(Guid.CreateVersion7(), code, _tenant, null, false, code, documentType, 1, null, null, Principals(approver).Single(), null)).ConfigureAwait(false);

    [When("the reminder rule {string} is saved with the recipients {string} and the escalation recipients {string}")]
    public async Task SaveReminderRule(string code, string recipients, string escalation) =>
        await Save(
            DefinitionKinds.ReminderRule,
            new ReminderRuleDefinitionRow(
                Guid.CreateVersion7(), code, _tenant, null, false, code, "permits",
                new WorkflowPointValue(WorkflowPointKinds.ByName("Stage"), "review"), new WorkflowPointValue(WorkflowPointKinds.ByName("Stage"), "issued"),
                "Met", 10, 3, "Email", Principals(recipients), 5, Principals(escalation))).ConfigureAwait(false);

    [Given("a stage {string} stored with the approver kind {string}")]
    public async Task StageStoredWithKind(string code, string kind)
    {
        ScratchDocumentRecordsDb.Require();
        await ScratchDocumentRecordsDb.Exec(
            $"INSERT INTO doc.WorkflowStageDefinition (Id, Code, TenantId, OrganizationId, Locked, Name, DocumentType, StageOrder, ApprovedByKind, ApprovedByValue) "
            + $"VALUES (NEWID(), '{code}', '{_tenant}', NULL, 0, '{code}', 'permit', 1, '{kind}', 'anyone')").ConfigureAwait(false);
    }

    [When("the tenant's stages are read")]
    public async Task ReadStages()
    {
        var read = await Connection.Execute<IReadOnlyList<IWorkflowStageDefinition>>(new ReadWorkflowStageDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        _refusals.Refusal = read.IsFailure ? read : null;
        _stages = read.IsSuccess ? read.Value ?? [] : [];
    }

    [Then("the tenant's document types hold {string} with the attributes {string} and the copy rule {string} to {string}")]
    public async Task DocumentTypeHolds(string code, string attributes, string from, string to)
    {
        var found = await ReadDocumentType(code).ConfigureAwait(false);
        found.Attributes.Select(attribute => attribute.AttributeCode).ShouldBe(attributes.Split(','));
        found.CopyRules.Select(rule => (rule.FromRecordAttribute, rule.ToDocumentAttribute)).ShouldBe([(from, to)]);
    }

    [Then("the tenant's document types hold {string} with the attributes {string} and no copy rule")]
    public async Task DocumentTypeHoldsNoCopyRule(string code, string attributes)
    {
        var found = await ReadDocumentType(code).ConfigureAwait(false);
        found.Attributes.Select(attribute => attribute.AttributeCode).ShouldBe(attributes.Split(','));
        found.CopyRules.ShouldBeEmpty();
    }

    [Then("the tenant's document types hold none")]
    public async Task DocumentTypesHoldNone()
    {
        var read = await Connection.Execute<IReadOnlyList<IDocumentTypeDefinition>>(new ReadDocumentTypeDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Then("the database holds no attribute row of the document type")]
    public async Task NoAttributeRow()
    {
        var read = await Connection.Execute<IReadOnlyList<IDocumentTypeDefinition>>(new ReadDocumentTypeDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);

        // The lists are read with their definition, so a row left behind shows only by asking the table: this step fails when the removal left one.
        await ScratchDocumentRecordsDb.Exec(
            $"IF EXISTS (SELECT 1 FROM doc.DocumentTypeAttribute WHERE DocumentTypeDefinitionId = '{_documentTypeId}') "
            + "THROW 50000, 'a removed document type left an attribute row', 1;").ConfigureAwait(false);
    }

    [Then("the removal is refused as DocumentDefinitionNotFound")]
    public void RemovalRefused() => _refusals.Refused("DocumentDefinitionNotFound");

    [Then("the tenant's attributes hold {string} with the choices {string}")]
    public async Task AttributeHolds(string code, string choices)
    {
        var read = await Connection.Execute<IReadOnlyList<IAttributeDefinition>>(new ReadAttributeDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().Single(attribute => attribute.Code == code).Choices.Select(choice => $"{choice.Code}={choice.Label}").ShouldBe(choices.Split(','));
    }

    [Then("the tenant's stages hold {string} approved by {string}")]
    public async Task StageHolds(string code, string approver)
    {
        await ReadStages().ConfigureAwait(false);
        _refusals.Refusal.ShouldBeNull();
        var principal = _stages.Single(stage => stage.Code == code).ApprovedBy.ShouldNotBeNull();
        $"{principal.Kind.Name}:{principal.Value}".ShouldBe(approver);
    }

    [Then("the tenant's reminder rules hold {string} with the recipients {string} and the escalation recipients {string}")]
    public async Task ReminderRuleHolds(string code, string recipients, string escalation)
    {
        var read = await Connection.Execute<IReadOnlyList<IReminderRuleDefinition>>(new ReadReminderRuleDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        var rule = read.Value.ShouldNotBeNull().Single(found => found.Code == code);
        rule.Recipients.Select(principal => $"{principal.Kind.Name}:{principal.Value}").ShouldBe(recipients.Split(','));
        rule.EscalationRecipients.Select(principal => $"{principal.Kind.Name}:{principal.Value}").ShouldBe(escalation.Split(','));
    }

    [Then("the read is refused as DocumentDefinitionBodyInvalid")]
    public void ReadRefused() => _refusals.Refused("DocumentDefinitionBodyInvalid");

    [Given("a requirement for a {string} on a record node of the organization")]
    public async Task ARequirement(string documentType)
    {
        ADatabase();
        _recordId = Guid.CreateVersion7();
        _requirementId = Guid.CreateVersion7();
        _ruleId = Guid.CreateVersion7();
        var started = await Connection.Execute<IOrganizationRevision>(new StartOrganizationRevisionCommand(_organization, _tenant), CancellationToken.None).ConfigureAwait(false);
        started.IsSuccess.ShouldBeTrue(started.CurrentMessage);
        _revision = started.Value.ShouldNotBeNull().Revision;

        var node = await Connection.Execute<long>(
            new SaveRecordNodeCommand(_organization, new RecordNodeRow(_recordId, _organization, "Pole", null, "Pole 12"), _revision), CancellationToken.None).ConfigureAwait(false);
        node.IsSuccess.ShouldBeTrue(node.CurrentMessage);
        _revision = node.Value;

        var saved = await Connection.Execute<long>(
            new SaveRecordRequirementCommand(_organization, new RecordRequirementRow(_requirementId, _recordId, documentType, null, _ruleId, "Open", null), _revision), CancellationToken.None).ConfigureAwait(false);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        _revision = saved.Value;
    }

    [When("the requirement is moved to {string} with the event {string} by {string}")]
    public async Task Move(string status, string outcome, string by)
    {
        _revisionBeforeLastMove = _revision;
        var moved = await MoveAt(status, outcome, by, _revision).ConfigureAwait(false);
        moved.IsSuccess.ShouldBeTrue(moved.CurrentMessage);
        _revision = moved.Value;
    }

    [When("the requirement is moved to {string} with the event {string} by {string} at the revision before the last move")]
    public async Task MoveStale(string status, string outcome, string by)
    {
        var moved = await MoveAt(status, outcome, by, _revisionBeforeLastMove).ConfigureAwait(false);
        _refusals.Refusal = moved.IsFailure ? moved : null;
    }

    [Then("the move is refused as DocumentRevisionConflict")]
    public void MoveRefused() => _refusals.Refused("DocumentRevisionConflict");

    [Then("the requirement stands {string}")]
    public async Task Stands(string status)
    {
        var read = await Connection.Execute<IReadOnlyList<IRecordRequirement>>(new ListRecordRequirementsCommand(_organization, _recordId), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        var requirement = read.Value.ShouldNotBeNull().Single(found => found.Id == _requirementId);
        requirement.Status.ShouldBe(status);
        requirement.RuleId.ShouldBe(_ruleId);
    }

    [Then("the requirement's history holds the events {string}")]
    public async Task History(string outcomes)
    {
        var read = await Connection.Execute<IReadOnlyList<IRequirementEvent>>(new ListRequirementEventsCommand(_organization, _requirementId), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().Select(step => step.Outcome).ShouldBe(outcomes.Split(','));
    }

    [When("a reminder at the level {string} by {string} about the requirement is recorded with the recipients {string}")]
    public async Task RecordReminder(string level, string channel, string recipients)
    {
        _reminder = new ReminderEntryRow(
            Guid.CreateVersion7(), _requirementId, null, null, "Permit due", level, channel, [.. recipients.Split(',')], DateTimeOffset.UtcNow, true, null);
        var recorded = await Connection.Execute<bool>(new RecordReminderCommand(_organization, _reminder), CancellationToken.None).ConfigureAwait(false);
        recorded.IsSuccess.ShouldBeTrue(recorded.CurrentMessage);
        recorded.Value.ShouldBeTrue();
    }

    [Then("the requirement's reminders hold the recipients {string}")]
    public async Task RemindersHold(string recipients)
    {
        var read = await Connection.Execute<IReadOnlyList<IReminderEntry>>(new ListReminderEntriesCommand(_organization, _requirementId), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().Single().Recipients.ShouldBe(recipients.Split(','));
    }

    [Then("recording the same reminder again writes nothing")]
    public async Task RecordedAgain()
    {
        var again = await Connection.Execute<bool>(new RecordReminderCommand(_organization, _reminder.ShouldNotBeNull()), CancellationToken.None).ConfigureAwait(false);
        again.IsSuccess.ShouldBeTrue(again.CurrentMessage);
        again.Value.ShouldBeFalse();
    }

    [Then("the organization's latest reminders skipping one hold none")]
    public async Task LatestSkippingOne()
    {
        var read = await Connection.Execute<IReadOnlyList<IReminderEntry>>(new ListLatestRemindersCommand(_organization, 1, 10), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Given("a workspace whose id the database made")]
    public async Task AWorkspace()
    {
        _workspaceId = await ScratchDocumentRecordsDb.NewDatabaseId().ConfigureAwait(false);
        _workspaceId.Version.ShouldBe(4);
    }

    [When("the document {string} is linked to the workspace")]
    public async Task LinkToTheWorkspace(string title)
    {
        _linkedDocumentId = Guid.CreateVersion7();
        var started = await Connection.Execute<IOrganizationRevision>(new StartOrganizationRevisionCommand(_organization, _tenant), CancellationToken.None).ConfigureAwait(false);
        started.IsSuccess.ShouldBeTrue(started.CurrentMessage);
        var saved = await Connection.Execute<long>(
            new SaveDocumentRecordCommand(
                _organization,
                new DocumentRecordRow(_linkedDocumentId, _organization, "WorkspaceDocument", title, "WorkspaceDocumentActive", null, DateTimeOffset.UtcNow, null),
                started.Value.ShouldNotBeNull().Revision),
            CancellationToken.None).ConfigureAwait(false);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        var linked = await Connection.Execute<long>(
            new AddDocumentLinkCommand(
                _organization,
                new DocumentLinkRow(Guid.CreateVersion7(), _organization, _linkedDocumentId, "BelongsToWorkspace", "Workspace", _workspaceId),
                saved.Value),
            CancellationToken.None).ConfigureAwait(false);
        linked.IsSuccess.ShouldBeTrue(linked.CurrentMessage);
    }

    [Then("the workspace's links hold the document {string}")]
    public async Task WorkspaceLinksHold(string title)
    {
        var links = await LinksTo(_workspaceId).ConfigureAwait(false);
        links.IsSuccess.ShouldBeTrue(links.CurrentMessage);
        var link = links.Value.ShouldNotBeNull().ShouldHaveSingleItem();
        link.DocumentId.ShouldBe(_linkedDocumentId);
        link.TargetId.ShouldBe(_workspaceId);
        var document = await Connection.Execute<IDocumentRecord>(new GetDocumentRecordCommand(_organization, link.DocumentId), CancellationToken.None).ConfigureAwait(false);
        document.IsSuccess.ShouldBeTrue(document.CurrentMessage);
        document.Value.ShouldNotBeNull().Title.ShouldBe(title);
    }

    [When("the links to a target with an empty id are listed")]
    public async Task ListLinksToNoId()
    {
        var links = await LinksTo(Guid.Empty).ConfigureAwait(false);
        _refusals.Refusal = links.IsFailure ? links : null;
    }

    [When("the organization's records are started")]
    public async Task StartRecords()
    {
        var started = await Connection.Execute<IOrganizationRevision>(new StartOrganizationRevisionCommand(_organization, _tenant), CancellationToken.None).ConfigureAwait(false);
        started.IsSuccess.ShouldBeTrue(started.CurrentMessage);
    }

    // No command reads the tenant back, so the step asks the table and fails when the row lacks it.
    [Then("the database holds the organization's revision with its tenant")]
    public Task RevisionHoldsItsTenant() =>
        ScratchDocumentRecordsDb.Exec(
            $"IF NOT EXISTS (SELECT 1 FROM doc.OrganizationRevision WHERE OrganizationId = '{_organization}' AND TenantId = '{_tenant}') "
            + "THROW 50000, 'the revision does not hold the tenant of its organization', 1;");

    [Then("the list is refused as DocumentRecordCommandRefused")]
    public void ListRefused() => _refusals.Refused("DocumentRecordCommandRefused");

    private Task<IGenericResult<IReadOnlyList<IDocumentLink>>> LinksTo(Guid targetId) =>
        Connection.Execute<IReadOnlyList<IDocumentLink>>(new ListLinksToCommand(_organization, "Workspace", targetId), CancellationToken.None);

    private static IEnumerable<KeyValuePair<string, string>> Pairs(string list) =>
        list.Split(',').Select(pair => pair.Split('=')).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1]));

    private static IReadOnlyList<IDefinitionPrincipal> Principals(string list) =>
        [.. list.Split(',').Select(pair => pair.Split(':')).Select(parts => (IDefinitionPrincipal)new PrincipalValue(PrincipalKinds.ByName(parts[0]), parts[1]))];

    private DocumentTypeDefinitionRow DocumentType(string code, string attributes, IReadOnlyList<IDocumentTypeCopyRule> copyRules) =>
        new(
            _documentTypeId, code, _tenant, null, false, code, null,
            [.. attributes.Split(',').Select(attribute => (IDocumentTypeAttribute)new DocumentTypeAttributeValue(attribute, false, false))],
            null, null, null, null, null, copyRules, null);

    private async Task Save(string kind, IScopedDefinition definition)
    {
        var saved = await Connection.Execute<bool>(new SaveDocumentDefinitionCommand(kind, definition), CancellationToken.None).ConfigureAwait(false);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
    }

    private async Task<IDocumentTypeDefinition> ReadDocumentType(string code)
    {
        var read = await Connection.Execute<IReadOnlyList<IDocumentTypeDefinition>>(new ReadDocumentTypeDefinitionsCommand(_tenant, null), CancellationToken.None).ConfigureAwait(false);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return read.Value.ShouldNotBeNull().Single(found => found.Code == code);
    }

    private Task<IGenericResult<long>> MoveAt(string status, string outcome, string by, long expectedRevision) =>
        Connection.Execute<long>(
            new MoveRequirementCommand(
                _organization,
                new RecordRequirementRow(_requirementId, _recordId, "Permit", null, _ruleId, status, null),
                new RequirementEventRow(Guid.CreateVersion7(), _requirementId, outcome, DateTimeOffset.UtcNow, by, null, null),
                expectedRevision),
            CancellationToken.None);

    private async Task RemoveUnknown(Guid? organization)
    {
        _unknownId = Guid.CreateVersion7();
        var removed = await Connection.Execute<bool>(
            new RemoveDocumentDefinitionCommand(DefinitionKinds.DocumentType, _tenant, organization, _unknownId), CancellationToken.None).ConfigureAwait(false);
        _refusals.Refusal = removed.IsFailure ? removed : null;
    }

    private void RefusalStates(string kind, Guid? organization)
    {
        var details = _refusals.Refusal.ShouldNotBeNull().Details.ShouldNotBeNull();
        details.GetValue<string>("Kind").ShouldBe(kind);
        details.GetValue<string>("DefinitionId").ShouldBe(_unknownId.ToString("D", CultureInfo.InvariantCulture));
        details.GetValue<string>("TenantId").ShouldBe(_tenant.ToString("D", CultureInfo.InvariantCulture));
        details.Data.ContainsKey("OrganizationId").ShouldBe(organization is not null);
        if (organization is { } held)
            details.GetValue<string>("OrganizationId").ShouldBe(held.ToString("D", CultureInfo.InvariantCulture));
    }
}
