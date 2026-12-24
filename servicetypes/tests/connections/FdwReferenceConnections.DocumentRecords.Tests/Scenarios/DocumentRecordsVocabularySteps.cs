using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Scenarios;

/// <summary>
/// The steps of DocumentRecordsVocabularies.feature (FDW-9111): the requirement status and outcome definitions go through the DocumentRecord
/// connection to a real SQL Server. A kind is one of the two names in the feature's examples; each has its row type and read command here.
/// </summary>
[Binding]
internal sealed class DocumentRecordsVocabularySteps
{
    private MsSqlDocumentRecordConnection? _connection;
    private Guid _tenant;
    private Guid _organization;
    private Guid _definitionId;
    private readonly ScenarioRefusal _refusals;

    public DocumentRecordsVocabularySteps(ScenarioRefusal refusals) => _refusals = refusals;

    private MsSqlDocumentRecordConnection Connection => _connection ?? throw new InvalidOperationException("a scenario step ran before its Given");

    [Given("a DocumentRecordsDb on SQL Server for the vocabularies and a tenant and an organization of its own")]
    public void ADatabase()
    {
        ScratchDocumentRecordsDb.Require();
        _connection = ScratchDocumentRecordsDb.Connect();
        _tenant = Guid.CreateVersion7();
        _organization = Guid.CreateVersion7();
    }

    [Given("the {word} {string} is saved for the tenant as {string}")]
    [When("the {word} {string} is saved for the tenant as {string}")]
    public async Task SaveForTenant(string kind, string code, string name) => await Save(kind, code, name, null).ConfigureAwait(false);

    [When("the {word} {string} is saved for the organization as {string}")]
    public async Task SaveForOrganization(string kind, string code, string name) => await Save(kind, code, name, _organization).ConfigureAwait(false);

    [When("the {word} {string} is removed from the tenant")]
    public async Task Remove(string kind, string code)
    {
        code.ShouldNotBeNullOrWhiteSpace();
        var removed = await Connection.Execute<bool>(new RemoveDocumentDefinitionCommand(kind, _tenant, null, _definitionId), CancellationToken.None).ConfigureAwait(false);
        _refusals.Refusal = removed.IsFailure ? removed : null;
    }

    [Then("the organization reads the {word} definitions {string}")]
    public async Task OrganizationReads(string kind, string codes) => (await Read(kind, _organization).ConfigureAwait(false)).ShouldBe(Split(codes));

    [Then("the tenant reads the {word} definitions {string}")]
    public async Task TenantReads(string kind, string codes) => (await Read(kind, null).ConfigureAwait(false)).ShouldBe(Split(codes));

    [Then("the save is refused as DocumentDefinitionBodyInvalid")]
    public void SaveRefused() => _refusals.Refused("DocumentDefinitionBodyInvalid");

    private static string[] Split(string codes) => codes.Length == 0 ? [] : codes.Split(',');

    private async Task Save(string kind, string code, string name, Guid? organization)
    {
        _definitionId = Guid.CreateVersion7();
        IScopedDefinition definition = kind == DefinitionKinds.RequirementStatus
            ? new RequirementStatusDefinitionRow(_definitionId, code, _tenant, organization, false, name)
            : new RequirementOutcomeDefinitionRow(_definitionId, code, _tenant, organization, false, name);
        var saved = await Connection.Execute<bool>(new SaveDocumentDefinitionCommand(kind, definition), CancellationToken.None).ConfigureAwait(false);
        _refusals.Refusal = saved.IsFailure ? saved : null;
        if (name.Trim().Length > 0)
            saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
    }

    private async Task<IReadOnlyList<string>> Read(string kind, Guid? organization)
    {
        if (kind == DefinitionKinds.RequirementStatus)
        {
            var statuses = await Connection.Execute<IReadOnlyList<IRequirementStatusDefinition>>(
                new ReadRequirementStatusDefinitionsCommand(_tenant, organization), CancellationToken.None).ConfigureAwait(false);
            statuses.IsSuccess.ShouldBeTrue(statuses.CurrentMessage);
            return [.. statuses.Value.ShouldNotBeNull().Select(found => found.Code)];
        }

        var outcomes = await Connection.Execute<IReadOnlyList<IRequirementOutcomeDefinition>>(
            new ReadRequirementOutcomeDefinitionsCommand(_tenant, organization), CancellationToken.None).ConfigureAwait(false);
        outcomes.IsSuccess.ShouldBeTrue(outcomes.CurrentMessage);
        return [.. outcomes.Value.ShouldNotBeNull().Select(found => found.Code)];
    }
}
