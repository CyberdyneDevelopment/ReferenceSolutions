using System;
using System.Data;
using System.Linq;
using Fdw.Documents.Records.Abstractions.Links;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Tests;

/// <summary>
/// What SQL Server is sent for a read of an organization's records (FDW-3731): every read filters by the organization, a list of what
/// belongs to one entity first finds that entity, and the definitions come from the platform, the tenant and the organization.
/// </summary>
[Collection(nameof(DocumentRecordsTestCollection))]
public sealed class ReadStatementsTests
{
    private static readonly Guid Organization = DocumentRecordsTestFixture.NewId();

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AListOfADocumentsFilesFindsTheDocumentFirst()
    {
        var document = DocumentRecordsTestFixture.NewId();

        var statement = ReadStatements.Media(Organization, document);

        statement.MustFind.ShouldBe("Document");
        statement.MustFindId.ShouldBe(document);
        statement.Text.ShouldStartWith("SELECT CASE WHEN EXISTS");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void EveryReadFiltersByTheOrganization()
    {
        var id = DocumentRecordsTestFixture.NewId();
        RecordStatement[] statements =
        [
            ReadStatements.Document(Organization, id), ReadStatements.Documents(Organization, "Permit"), ReadStatements.Media(Organization, id),
            ReadStatements.Node(Organization, id), ReadStatements.TopNodes(Organization), ReadStatements.Children(Organization, id),
            ReadStatements.AttributeValues(Organization, id), ReadStatements.StateChanges(Organization, id), ReadStatements.Requirements(Organization, id),
            ReadStatements.Reminders(Organization, id), ReadStatements.Revision(Organization), ReadStatements.LinksFrom(Organization, id),
            ReadStatements.LinksTo(Organization, LinkTargetKinds.Record, id),
        ];

        statements.ShouldAllBe(statement => statement.Text.Contains("OrganizationId = @OrganizationId", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RemovedLinksAreNotListed()
    {
        ReadStatements.LinksFrom(Organization, DocumentRecordsTestFixture.NewId()).Text.ShouldContain("RemovedAt IS NULL");
        ReadStatements.LinksTo(Organization, LinkTargetKinds.Document, DocumentRecordsTestFixture.NewId()).Text.ShouldContain("RemovedAt IS NULL");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void OnlyDocumentAndRecordTargetsAreChecked()
    {
        ReadStatements.TargetFound(Organization, LinkTargetKinds.Document, DocumentRecordsTestFixture.NewId()).ShouldNotBeNull().Text.ShouldContain("doc.DocumentRecord");
        ReadStatements.TargetFound(Organization, LinkTargetKinds.Record, DocumentRecordsTestFixture.NewId()).ShouldNotBeNull().Text.ShouldContain("doc.RecordNode");
        ReadStatements.TargetFound(Organization, "Vehicle", DocumentRecordsTestFixture.NewId()).ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void DefinitionsComeFromThePlatformTheTenantAndTheOrganization()
    {
        var statement = DefinitionStatements.DocumentTypes(DocumentRecordsTestFixture.NewId(), null);
        using var command = statement.Command();

        statement.Text.ShouldContain("(TenantId IS NULL AND OrganizationId IS NULL)");
        statement.Text.ShouldContain("(TenantId = @TenantId AND OrganizationId IS NULL)");
        statement.Text.ShouldContain("(@OrganizationId IS NOT NULL AND TenantId = @TenantId AND OrganizationId = @OrganizationId)");
        command.Parameters["@OrganizationId"].SqlDbType.ShouldBe(SqlDbType.UniqueIdentifier);
        command.Parameters["@OrganizationId"].Value.ShouldBe(DBNull.Value);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ADefinitionsListsComeBackWithItInPositionOrder()
    {
        var tenant = DocumentRecordsTestFixture.NewId();

        DefinitionStatements.DocumentTypes(tenant, null).Text.ShouldContain("FROM doc.DocumentTypeAttribute a WHERE a.DocumentTypeDefinitionId = t.Id ORDER BY a.Position FOR JSON PATH");
        DefinitionStatements.DocumentTypes(tenant, null).Text.ShouldContain("FROM doc.DocumentTypeCopyRule c WHERE c.DocumentTypeDefinitionId = t.Id ORDER BY c.Position FOR JSON PATH");
        DefinitionStatements.Attributes(tenant, null).Text.ShouldContain("FROM doc.AttributeChoice c WHERE c.AttributeDefinitionId = t.Id ORDER BY c.Position FOR JSON PATH");
        DefinitionStatements.ReminderRules(tenant, null).Text.ShouldContain("FROM doc.ReminderRuleRecipient r WHERE r.ReminderRuleDefinitionId = t.Id ORDER BY r.Position FOR JSON PATH");
        DefinitionStatements.ReminderRules(tenant, null).Text.ShouldContain("FROM doc.ReminderRuleEscalationRecipient e WHERE e.ReminderRuleDefinitionId = t.Id ORDER BY e.Position FOR JSON PATH");
        DefinitionStatements.Workflows(tenant, null).Text.ShouldContain("FROM doc.WorkflowDefinition AS t");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AnOrganizationsRequirementsAreListedByStatusEarliestDueFirstWithThoseWithoutADateLast()
    {
        var statement = ReadStatements.OrganizationRequirements(DocumentRecordsTestFixture.NewId(), ["Open", "Held"], new DateOnly(2026, 12, 31), 20, 10);

        statement.Text.ShouldContain("Status IN (@Status0, @Status1)");
        statement.Text.ShouldContain("ORDER BY CASE WHEN DueDate IS NULL THEN 1 ELSE 0 END, DueDate, RowId");
        statement.Text.ShouldContain("OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY");
        statement.Parameters.Select(parameter => parameter.ParameterName).ShouldBe(["@OrganizationId", "@DueOnOrBefore", "@Skip", "@Take", "@Status0", "@Status1"]);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequirementsByStatusListEveryStatusWhenNoneIsNamed()
    {
        ReadStatements.RequirementsByStatus(DocumentRecordsTestFixture.NewId(), null).Text.ShouldContain("(@Status IS NULL OR Status = @Status)");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequirementEventsAreListedOldestFirstAfterFindingTheRequirement()
    {
        var statement = ReadStatements.RequirementEvents(DocumentRecordsTestFixture.NewId(), DocumentRecordsTestFixture.NewId());

        statement.MustFind.ShouldBe("Requirement");
        statement.Text.ShouldContain("FROM doc.RequirementEvent");
        statement.Text.ShouldContain("ORDER BY At, RowId");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RequirementStatusesAndOutcomesAreReadFromTheirOwnTables()
    {
        var tenant = DocumentRecordsTestFixture.NewId();

        DefinitionStatements.RequirementStatuses(tenant, null).Text.ShouldContain("FROM doc.RequirementStatusDefinition AS t");
        DefinitionStatements.RequirementOutcomes(tenant, null).Text.ShouldContain("FROM doc.RequirementOutcomeDefinition AS t");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RemindersComeBackWithTheirRecipientsInPositionOrder()
    {
        var organization = DocumentRecordsTestFixture.NewId();

        ReadStatements.LatestReminders(organization, 20, 10).Text.ShouldContain("OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY");
        ReadStatements.DocumentReminders(organization, DocumentRecordsTestFixture.NewId()).Text.ShouldContain("FROM doc.ReminderRecipient r WHERE r.OrganizationId = e.OrganizationId AND r.ReminderEntryId = e.Id ORDER BY r.Position FOR JSON PATH");
    }
}
