using System;
using System.Linq;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Documents.Records.Abstractions.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Writers;

namespace FdwReferenceConnections.DocumentRecords.Tests;

/// <summary>
/// What SQL Server is sent to save or remove a definition (FDW-9096): its row at the level its ids say, each child list replaced in position
/// order, every value a parameter. No SQL Server is involved: the statements are built and read.
/// </summary>
[Collection(nameof(DocumentRecordsTestCollection))]
public sealed class DefinitionWriterTests
{
    private static readonly Guid Tenant = DocumentRecordsTestFixture.NewId();

    private static MsSqlDocumentRecordConnection Connection() => new(DocumentRecordsTestFixture.SqlServer());

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADefinitionIsWrittenInPlaceAtItsLevelOrInserted()
    {
        var definition = new WorkflowDefinitionRow(DocumentRecordsTestFixture.NewId(), "permit", Tenant, null, false, "Permit", null);

        var saved = DocumentDefinitionWriters.ByName("Workflow").Save(definition, Tenant, Connection());

        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        var statements = saved.Value.ShouldNotBeNull();
        statements.Select(statement => statement.Name).ShouldBe(["SaveWorkflow"]);
        statements[0].Text.ShouldContain("UPDATE doc.WorkflowDefinition");
        statements[0].Text.ShouldContain("WHERE Id = @Id AND TenantId = @TenantId AND ((@OrganizationId IS NULL AND OrganizationId IS NULL) OR OrganizationId = @OrganizationId)");
        statements[0].Text.ShouldContain("IF @@ROWCOUNT = 0");
        statements[0].Parameters.Select(parameter => parameter.ParameterName).ShouldBe(["@Id", "@Code", "@TenantId", "@OrganizationId", "@Locked", "@Name", "@Description"]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADocumentTypeReplacesItsAttributesAndCopyRulesInPositionOrder()
    {
        var definition = new DocumentTypeDefinitionRow(
            DocumentRecordsTestFixture.NewId(), "permit", Tenant, null, false, "Permit", null,
            [new DocumentTypeAttributeValue("Issuer", true, false), new DocumentTypeAttributeValue("Expires", false, true)],
            null, null, null, null, null,
            [new DocumentTypeCopyRuleValue("Pole", "Location")],
            null);

        var saved = DocumentDefinitionWriters.ByName("DocumentType").Save(definition, Tenant, Connection());

        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        var statements = saved.Value.ShouldNotBeNull();
        statements.Select(statement => statement.Name).ShouldBe(["SaveDocumentType", "SaveDocumentTypeChildren", "SaveDocumentTypeChildren"]);
        statements[1].Text.ShouldContain("DELETE FROM doc.DocumentTypeAttribute WHERE DocumentTypeDefinitionId = @Id;");
        statements[1].Text.ShouldContain("VALUES (@Id, 0, @c0_0_0, @c0_0_1, @c0_0_2), (@Id, 1, @c0_1_0, @c0_1_1, @c0_1_2)");
        statements[2].Text.ShouldContain("INSERT INTO doc.DocumentTypeCopyRule (DocumentTypeDefinitionId, Position, FromRecordAttribute, ToDocumentAttribute)");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADocumentTypeWithNoAttributesClearsTheOldOnesAndWritesNone()
    {
        var definition = new DocumentTypeDefinitionRow(DocumentRecordsTestFixture.NewId(), "permit", Tenant, null, false, "Permit", null, [], null, null, null, null, null, [], null);

        var statements = DocumentDefinitionWriters.ByName("DocumentType").Save(definition, Tenant, Connection()).Value.ShouldNotBeNull();

        statements[1].Text.ShouldNotContain("INSERT");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADefinitionWithABlankNameIsRefusedAndNothingStandsInForIt()
    {
        var definition = new WorkflowDefinitionRow(DocumentRecordsTestFixture.NewId(), "permit", Tenant, null, false, " ", null);

        var saved = DocumentDefinitionWriters.ByName("Workflow").Save(definition, Tenant, Connection());

        saved.IsFailure.ShouldBeTrue();
        saved.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName("DocumentDefinitionBodyInvalid"));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADefinitionOfAnotherKindIsRefusedByName()
    {
        var definition = new WorkflowDefinitionRow(DocumentRecordsTestFixture.NewId(), "permit", Tenant, null, false, "Permit", null);

        var saved = DocumentDefinitionWriters.ByName("DocumentType").Save(definition, Tenant, Connection());

        saved.IsFailure.ShouldBeTrue();
        saved.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName("DocumentDefinitionBodyInvalid"));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ARemovalDeletesTheChildrenOfTheDefinitionAtThatLevelThenTheDefinition()
    {
        var statements = DocumentDefinitionWriters.ByName("DocumentType").Remove(Tenant, null, DocumentRecordsTestFixture.NewId());

        statements.Select(statement => statement.Name).ShouldBe(["RemoveDocumentTypeChildren", "RemoveDocumentTypeChildren", "RemoveDocumentType"]);
        statements[0].Text.ShouldContain("DELETE c FROM doc.DocumentTypeAttribute c JOIN doc.DocumentTypeDefinition p ON p.Id = c.DocumentTypeDefinitionId WHERE p.Id = @Id AND p.TenantId = @TenantId");
        statements[2].Text.ShouldStartWith("DELETE p FROM doc.DocumentTypeDefinition p WHERE p.Id = @Id AND p.TenantId = @TenantId");
        statements[2].Parameters.Select(parameter => parameter.ParameterName).ShouldBe(["@Id", "@TenantId", "@OrganizationId"]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "CoreFramework")]
    public void EveryKindOfDefinitionHasAWriter()
    {
        DocumentDefinitionWriters.All().Select(writer => writer.Name).Order().ShouldBe(
            [DefinitionKinds.Attribute, DefinitionKinds.DocumentType, DefinitionKinds.LinkKind, DefinitionKinds.RecordKind, DefinitionKinds.ReminderRule, DefinitionKinds.RequirementOutcome, DefinitionKinds.RequirementRule, DefinitionKinds.RequirementStatus, DefinitionKinds.Workflow, DefinitionKinds.WorkflowStage]);
    }
}
